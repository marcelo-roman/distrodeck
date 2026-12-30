using Distrodeck.Application.Audit;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Sessions;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Sessions;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Infrastructure.Settings;

namespace Distrodeck.Tests;

public sealed class WorkSessionTests : IDisposable
{
    private static readonly SessionPlace App = new("Ubuntu", "/home/ana/projects/app");
    private static readonly SessionPlace Site = new("Ubuntu", "/home/ana/projects/site");
    private static readonly SessionPlace InDebian = Site with { Distribution = "Debian" };

    // Only a test that fails waits for this long.
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly string _folder = Directory.CreateTempSubdirectory().FullName;
    private readonly FakeDistributionGateway _gateway = new(Fakes.Distribution("Ubuntu", isDefault: true), Fakes.Distribution("docker-desktop")) { Running = { "Ubuntu" } };
    private readonly FakeClock _clock = new();
    private readonly PresentationTests.FakeVm _vm;
    private readonly FakeContainerEngine _engine;
    private FakeSessionTerminal _terminal;
    private BreakableStore _settings;
    private AuditTrail _audit = null!;
    private VmWatcher _watcher = null!;
    private SessionRecords _records = null!;
    private WorkSessionService _sessions = null!;
    private Action<string> _openEditor;

    public WorkSessionTests()
    {
        _vm = new() { Current = On() };
        _engine = new(_gateway.Calls);
        _openEditor = _ => _gateway.Calls.Add("editor");
        _settings = new(new JsonSettingsStore(_folder));
        _terminal = new(_gateway.Calls);
        Start();
    }

    // The questions do not change anything.
    private IEnumerable<string> Changes => _gateway.Calls.Where(c => c is not "running" && !c.StartsWith("ask ", StringComparison.Ordinal));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public async Task Containers_start_first_then_the_commands_then_the_editor()
    {
        Define(App, ["db", "cache"], ["npm run api", "npm run web"]);
        await OpenAsync(App);
        Assert.Equal(["start db", "start cache", "run npm run api", "run npm run web", "editor"], Changes);
        Assert.True(_records.FindOpen(App)!.IsComplete);
    }

    [Fact]
    public async Task Close_stops_what_the_session_started_and_leaves_the_editor()
    {
        Define(App, ["db", "cache"], ["npm run api", "npm run web"]);
        await OpenAsync(App);
        _gateway.Calls.Clear();
        var closing = await _sessions.CloseAsync(App);
        Assert.Equal(["end npm run web", "end npm run api", "stop cache", "stop db"], Changes);
        Assert.Equal((0, 0), (closing.Containers.Count, closing.Commands.Count));
        Assert.Null(_records.FindOpen(App));
    }

    [Fact]
    public async Task Close_never_stops_what_was_running_before_the_session()
    {
        _engine.StartOutside("db");
        _terminal.StartByHand("cd '/home/ana/projects/app' && npm run api");
        Define(App, ["db", "cache"], ["npm run api", "npm run web"]);
        await OpenAsync(App);
        Assert.Equal(["start cache", "run npm run web", "editor"], Changes);

        _gateway.Calls.Clear();
        await _sessions.CloseAsync(App);
        Assert.Equal(["end npm run web", "stop cache"], Changes);
        Assert.Equal(["db"], _engine.Running);
        Assert.True(_terminal.IsRunning("Ubuntu", "cd '/home/ana/projects/app' && npm run api"));
    }

    [Theory]
    [InlineData("db", "", "")]
    [InlineData("cache", "start db", "db")]
    [InlineData("npm run api", "start db,start cache", "db,cache")]
    [InlineData("npm run web", "start db,start cache,run npm run api", "db,cache,npm run api")]
    [InlineData(null, "start db,start cache,run npm run api,run npm run web", "db,cache,npm run api,npm run web")]
    public async Task A_step_that_fails_stops_the_next_ones_and_tells_what_is_running(string? failed, string before, string running)
    {
        Define(App, ["db", "cache"], ["npm run api", "npm run web"]);
        _engine.Failing.Add($"start {failed}");
        if (failed is not null) _terminal.Ends[failed] = 1;
        if (failed is null) _openEditor = _ => throw new ProgramNotFoundException("Zed");

        var error = await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App));
        Assert.Equal((failed, running), (error.Step, string.Join(',', error.Running)));
        Assert.Equal(before, string.Join(',', Changes.Where(c => failed is null || !c.EndsWith(failed, StringComparison.Ordinal))));
        Assert.Equal(running.Length > 0 ? false : null, _records.FindOpen(App)?.IsComplete);
    }

    [Fact]
    public async Task An_incomplete_session_closes_what_it_started()
    {
        Define(App, ["db", "cache"], []);
        _engine.Failing.Add("start cache");
        await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App));
        _gateway.Calls.Clear();
        await _sessions.CloseAsync(App);
        Assert.Equal(["stop db"], Changes);
    }

    [Fact]
    public async Task Opening_an_open_session_has_no_effect()
    {
        Define(App, ["db"], ["npm run web"]);
        await Task.WhenAll(OpenAsync(App), OpenAsync(App));
        var open = _records.FindOpen(App);
        _gateway.Calls.Clear();
        await OpenAsync(App);
        Assert.Empty(_gateway.Calls);
        Assert.Same(open, _records.FindOpen(App));
        Assert.Single(_audit.Entries);
    }

    [Fact]
    public async Task Without_a_session_there_is_nothing_to_open_or_to_close()
    {
        await OpenAsync(App);
        await _sessions.CloseAsync(App);
        Assert.Empty(_gateway.Calls);
        Assert.Empty(_audit.Entries);
    }

    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(0, 1, false)]
    [InlineData(2999, 1, false)]
    [InlineData(3000, 1, true)]
    public async Task A_command_counts_as_started_when_it_ends_well_or_is_still_running_after_the_trial(int milliseconds, int exitCode, bool isStarted)
    {
        Define(App, [], ["docker compose up -d", "npm run web"]);
        if (milliseconds == 0) _terminal.Ends["docker compose up -d"] = exitCode;
        _terminal.Ends["npm run web"] = 0;
        var opening = _sessions.OpenAsync(App);
        _clock.Now += TimeSpan.FromMilliseconds(milliseconds);
        if (milliseconds > 0 && milliseconds < WorkSessionService.CommandTrial.TotalMilliseconds) _terminal.End("docker compose up -d", exitCode);

        if (isStarted) await opening.WaitAsync(Patience);
        else Assert.Equal(exitCode, Assert.IsType<CommandFailedException>((await Assert.ThrowsAsync<SessionStepException>(() => opening.WaitAsync(Patience))).Cause).ExitCode);
        Assert.Equal(isStarted, Changes.Contains("run npm run web"));
    }

    [Fact]
    public async Task The_session_survives_a_restart_of_the_app()
    {
        _engine.StartOutside("cache");
        Define(App, ["db", "cache"], ["npm run web"]);
        await OpenAsync(App);

        RestartApp();
        Assert.True(_records.FindOpen(App)!.IsComplete);
        Assert.Empty(_gateway.Calls);
        await OpenAsync(App);
        Assert.Empty(_gateway.Calls);

        await _sessions.CloseAsync(App);
        Assert.Equal(["stop db"], Changes);
        Assert.Equal(["cache"], _engine.Running);

        RestartApp();
        Assert.Null(_records.FindOpen(App));
        Assert.Equal(["db", "cache"], _records.Find(App)!.Containers.Select(c => c.Name));
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(true, "db")]
    public async Task A_container_stopped_and_maybe_started_again_by_somebody_else_is_left_alone(bool isStartedAgain, string kept)
    {
        Define(App, ["db"], []);
        await OpenAsync(App);
        _engine.StopOutside("db");
        if (isStartedAgain) _engine.StartOutside("db");
        var closing = await _sessions.CloseAsync(App);
        Assert.DoesNotContain("stop db", _gateway.Calls);
        Assert.Equal(kept, string.Join(',', closing.Containers.Where(c => c.Reason is LeftReason.StartedAgain).Select(c => c.Name)));
        Assert.Null(_records.FindOpen(App));
    }

    [Fact]
    public async Task A_container_whose_start_is_unknown_is_never_stopped()
    {
        _engine.TellsStarts = false;
        Define(App, ["db"], []);
        await OpenAsync(App);
        await AssertLeftAsUnknownAsync();
    }

    [Fact]
    public async Task A_container_whose_start_could_not_be_read_counts_as_started()
    {
        _engine.OnStarted = () => _engine.Failing.Add("ask db");
        Define(App, ["db"], []);
        await OpenAsync(App);
        Assert.True(_records.FindOpen(App)!.IsComplete);

        _engine.Failing.Clear();
        await AssertLeftAsUnknownAsync();
    }

    [Fact]
    public async Task A_container_that_runs_although_its_start_failed_is_of_the_session()
    {
        _engine.StartAndFail.Add("db");
        Define(App, ["db"], []);
        var error = await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App));
        Assert.Equal(("db", "start db took too long"), (error.Step, error.Cause.Message));
        Assert.Equal(["db"], error.Running);

        Assert.Empty((await _sessions.CloseAsync(App)).Containers);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task A_failed_start_that_cannot_be_checked_is_kept_without_saying_that_it_runs()
    {
        _engine.StartAndFail.Add("db");
        _engine.OnStarted = () => _engine.Failing.Add("ask db");
        Define(App, ["db"], []);
        var error = await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App));
        Assert.Equal("start db took too long", error.Cause.Message);
        Assert.Empty(error.Running);

        _engine.Failing.Clear();
        await AssertLeftAsUnknownAsync();
    }

    [Fact]
    public async Task A_container_that_ends_right_after_starting_is_not_a_failed_step_and_is_not_running()
    {
        _engine.EndAtOnce.Add("db");
        _engine.Failing.Add("start cache");
        Define(App, ["db", "cache"], []);
        var error = await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App));
        Assert.Equal("cache", error.Step);
        Assert.Empty(error.Running);
    }

    [Fact]
    public async Task If_the_app_exits_while_a_container_starts_the_session_still_knows_it()
    {
        _engine.Held["start db"] = new();
        Define(App, ["db"], []);
        _ = _sessions.OpenAsync(App);

        RestartApp();
        _engine.StartOutside("db");
        Assert.False(_records.FindOpen(App)!.IsComplete);
        await AssertLeftAsUnknownAsync();
    }

    [Fact]
    public async Task If_the_app_exits_in_the_middle_of_opening_the_session_stops_what_it_had_started()
    {
        _engine.Held["start cache"] = new();
        Define(App, ["db", "cache"], []);
        _ = _sessions.OpenAsync(App);

        RestartApp();
        Assert.False(_records.FindOpen(App)!.IsComplete);
        await _sessions.CloseAsync(App);
        Assert.Equal(["stop db"], Changes);
    }

    [Fact]
    public async Task Sessions_change_one_at_a_time()
    {
        var held = _engine.Held["start db"] = new();
        Define(App, ["db"], []);
        Define(Site, ["db"], []);
        var opening = new[] { _sessions.OpenAsync(App), _sessions.OpenAsync(Site) };
        Assert.Single(_gateway.Calls, "ask db");

        held.SetResult();
        await Task.WhenAll(opening);
        Assert.Single(_gateway.Calls, "start db");
        Assert.Equal([ContainerOrigin.Started, ContainerOrigin.AlreadyOn], new[] { App, Site }.Select(OriginOfDb));
    }

    [Theory]
    [InlineData(0, 1, 2)]
    [InlineData(0, 2, 1)]
    [InlineData(1, 0, 2)]
    [InlineData(1, 2, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(2, 1, 0)]
    public async Task The_last_open_session_that_uses_a_container_stops_it(params int[] order)
    {
        SessionPlace[] places = [App, Site, new("Ubuntu", "/home/ana/projects/api")];
        foreach (var place in places)
        {
            Define(place, ["db"], []);
            await OpenAsync(place);
        }

        foreach (var index in order[..2])
        {
            await _sessions.CloseAsync(places[index]);
            Assert.Equal(["db"], _engine.Running);
        }

        Assert.Empty((await _sessions.CloseAsync(places[order[2]])).Containers);
        Assert.Empty(_engine.Running);
        Assert.Single(_gateway.Calls, "stop db");
    }

    [Fact]
    public async Task Close_tells_that_another_session_uses_the_container_and_who_started_it_does_not_change()
    {
        await OpenBothAsync("db");
        Assert.Equal([ContainerOrigin.Started, ContainerOrigin.AlreadyOn], new[] { App, Site }.Select(OriginOfDb));
        Assert.Equal([new LeftContainer("db", LeftReason.UsedByAnotherSession)], (await _sessions.CloseAsync(App)).Containers);
        Assert.Equal(ContainerOrigin.Received, OriginOfDb(Site));
    }

    [Fact]
    public async Task A_container_that_was_on_before_the_sessions_is_stopped_by_none()
    {
        _engine.StartOutside("db");
        await OpenBothAsync("db");
        await _sessions.CloseAsync(App);
        await _sessions.CloseAsync(Site);
        Assert.Equal(["db"], _engine.Running);
    }

    [Fact]
    public async Task A_received_container_that_somebody_else_started_again_is_left_alone()
    {
        await OpenBothAsync("db");
        await _sessions.CloseAsync(App);
        _engine.StopOutside("db");
        _engine.StartOutside("db");
        Assert.Equal([new LeftContainer("db", LeftReason.StartedAgain)], (await _sessions.CloseAsync(Site)).Containers);
        Assert.Equal(["db"], _engine.Running);
    }

    [Fact]
    public async Task A_received_container_is_still_stopped_after_a_restart_of_the_app()
    {
        await OpenBothAsync("db");
        await _sessions.CloseAsync(App);
        RestartApp();
        await _sessions.CloseAsync(Site);
        Assert.Empty(_engine.Running);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task If_the_app_exits_in_the_middle_of_closing_the_shared_container_still_stops_with_the_last_session(bool isStarterLast)
    {
        await OpenBothAsync("cache", "db");
        _gateway.Calls.Clear();
        _engine.Held["ask cache"] = new();
        _ = _sessions.CloseAsync(App);
        Assert.Contains("ask cache", _gateway.Calls);

        _engine.Held.Clear();
        RestartApp();
        Assert.Equal([ContainerOrigin.Started, ContainerOrigin.Received], new[] { App, Site }.Select(OriginOfDb));
        await _sessions.CloseAsync(isStarterLast ? Site : App);
        Assert.Equal(["cache", "db"], _engine.Running);
        Assert.Equal(isStarterLast ? ContainerOrigin.Started : ContainerOrigin.Received, OriginOfDb(isStarterLast ? App : Site));
        await _sessions.CloseAsync(isStarterLast ? App : Site);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task A_shared_container_stays_on_when_the_session_that_receives_it_cannot_be_saved()
    {
        await OpenBothAsync("db");
        _settings.Failure = new IOException("disk full");
        await Assert.ThrowsAsync<IOException>(() => _sessions.CloseAsync(App));
        Assert.Equal(["db"], _engine.Running);
        Assert.NotNull(_records.FindOpen(App));

        RestartApp();
        await _sessions.CloseAsync(App);
        Assert.Equal(["db"], _engine.Running);
        await _sessions.CloseAsync(Site);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task A_session_that_ended_does_not_receive_a_container()
    {
        foreach (var place in new[] { App, Site })
        {
            _records.Save(place, new([new("db", ContainerEngine.Wsl)], [], false));
            await OpenAsync(place);
        }

        _vm.Current = VmSample.Off with { ContainerMemoryBytes = 1 };
        _watcher.Tick();
        Assert.Equal([App], _records.ListOpen().Select(o => o.Place));
        Assert.Empty((await _sessions.CloseAsync(App)).Containers);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task A_session_that_had_another_start_of_the_container_still_uses_it()
    {
        _engine.StartOutside("db");
        Define(Site, ["db"], []);
        await OpenAsync(Site);
        _engine.StopOutside("db");
        Define(App, ["db"], []);
        await OpenAsync(App);

        await _sessions.CloseAsync(App);
        Assert.Equal(["db"], _engine.Running);
        await _sessions.CloseAsync(Site);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task A_container_that_another_session_started_again_is_stopped_by_that_one()
    {
        Define(App, ["db"], []);
        Define(Site, ["db"], []);
        await OpenAsync(App);
        _engine.StopOutside("db");
        await OpenAsync(Site);

        Assert.Equal([new LeftContainer("db", LeftReason.StartedAgain)], (await _sessions.CloseAsync(App)).Containers);
        Assert.Equal(["db"], _engine.Running);
        await _sessions.CloseAsync(Site);
        Assert.Empty(_engine.Running);
    }

    [Theory]
    [InlineData("db-id 1", true)]
    [InlineData("db-id 0", true)]
    [InlineData("id-in-debian 1", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public async Task A_container_of_another_distribution_is_the_same_only_with_the_same_id(string? startId, bool isSame)
    {
        _gateway.Registered.Add(Fakes.Distribution(InDebian.Distribution));
        await OpenWithDebianAsync(startId);
        await _sessions.CloseAsync(App);
        Assert.Equal(isSame ? ["db"] : [], _engine.Running);
    }

    [Fact]
    public async Task A_session_of_a_removed_distribution_does_not_receive_a_container()
    {
        await OpenWithDebianAsync("db-id 1");
        Assert.Contains(InDebian, _records.ListOpen().Select(o => o.Place));
        await _sessions.CloseAsync(App);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task What_fails_to_stop_does_not_keep_the_others_running_and_can_be_tried_again()
    {
        Define(App, ["db", "cache"], ["npm run web"]);
        await OpenAsync(App);
        _engine.Failing.Add("stop cache");
        var error = await Assert.ThrowsAsync<SessionNotClosedException>(() => _sessions.CloseAsync(App));
        Assert.Equal(["cache"], error.Running);
        Assert.Equal(["cache"], _engine.Running);
        Assert.Equal(AuditOutcome.Failed, _audit.Entries[0].Outcome);

        _engine.Failing.Clear();
        _gateway.Calls.Clear();
        await _sessions.CloseAsync(App);
        Assert.Equal(["stop cache"], Changes);
        Assert.Null(_records.FindOpen(App));
    }

    [Fact]
    public async Task A_command_that_fails_to_stop_does_not_keep_the_rest_running()
    {
        Define(App, ["db"], ["npm run api", "npm run web"]);
        await OpenAsync(App);
        _terminal.Failing.Add("npm run web");
        _gateway.Calls.Clear();
        var error = await Assert.ThrowsAsync<SessionNotClosedException>(() => _sessions.CloseAsync(App));
        Assert.Equal(["npm run web"], error.Running);
        Assert.Equal(["end npm run web", "end npm run api", "stop db"], Changes);
        Assert.Equal(["npm run web"], _records.FindOpen(App)!.Commands.Select(c => c.Text));
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public async Task A_failure_to_save_does_not_keep_anything_running(Type failure)
    {
        Define(App, ["db", "cache"], ["npm run web"]);
        await OpenAsync(App);
        _settings.Failure = (Exception)Activator.CreateInstance(failure)!;
        _gateway.Calls.Clear();
        await Assert.ThrowsAsync(failure, () => _sessions.CloseAsync(App));
        Assert.Equal(["end npm run web", "stop cache", "stop db"], Changes);
    }

    [Theory]
    [InlineData(typeof(IOException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    public async Task A_failure_to_save_while_opening_is_a_failed_step_and_what_started_can_be_closed(Type failure)
    {
        Define(App, ["db"], ["npm run web"]);
        _engine.OnStarted = () => _settings.Failure = (Exception)Activator.CreateInstance(failure)!;
        Assert.IsType(failure, (await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App))).Cause);
        Assert.DoesNotContain("run npm run web", Changes);

        _settings.Failure = null;
        await _sessions.CloseAsync(App);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task With_the_engine_down_the_session_does_not_open_and_does_not_close()
    {
        Define(App, ["db"], []);
        _engine.IsDown = true;
        await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App));
        Assert.Null(_records.FindOpen(App));

        _engine.IsDown = false;
        await OpenAsync(App);
        _engine.IsDown = true;
        await Assert.ThrowsAsync<SessionNotClosedException>(() => _sessions.CloseAsync(App));
        Assert.NotNull(_records.FindOpen(App));
    }

    [Fact]
    public async Task Closing_the_session_of_a_stopped_distribution_does_not_start_it()
    {
        Define(App, ["db"], ["npm run web"]);
        await OpenAsync(App);
        _gateway.Running.Clear();
        _gateway.Calls.Clear();
        await _sessions.CloseAsync(App);
        Assert.Equal(["end npm run web", "running"], _gateway.Calls);
        Assert.Null(_records.FindOpen(App));
    }

    [Fact]
    public async Task Containers_of_docker_desktop_wait_for_the_distribution_instead_of_starting_it()
    {
        Define(App, ["db"], []);
        _gateway.Running.Add("docker-desktop");
        await OpenAsync(App);
        _gateway.Running.Remove("Ubuntu");
        _gateway.Calls.Clear();
        var error = await Assert.ThrowsAsync<SessionNotClosedException>(() => _sessions.CloseAsync(App));
        Assert.Equal("Ubuntu", Assert.IsType<DistributionStoppedException>(error.Cause).Distribution);
        Assert.Equal(["running"], _gateway.Calls);

        _gateway.Running.Add("Ubuntu");
        await _sessions.CloseAsync(App);
        Assert.Empty(_engine.Running);
    }

    [Theory]
    [InlineData(ContainerEngine.Docker, "docker-desktop", true)]
    [InlineData(ContainerEngine.Docker, "podman-machine-default", true)]
    [InlineData(ContainerEngine.Podman, "docker-desktop", false)]
    [InlineData(ContainerEngine.Podman, "podman-machine-default", true)]
    public async Task Only_an_engine_that_another_distribution_shares_waits_for_the_distribution(ContainerEngine engine, string other, bool isWaiting)
    {
        _gateway.Registered.Add(Fakes.Distribution("podman-machine-default"));
        _records.Save(App, new([new("db", engine)], [], false));
        _gateway.Running.Add(other);
        await OpenAsync(App);
        _gateway.Running.Remove("Ubuntu");
        _gateway.Calls.Clear();

        if (isWaiting) await Assert.ThrowsAsync<SessionNotClosedException>(() => _sessions.CloseAsync(App));
        else await _sessions.CloseAsync(App);
        Assert.Equal(["running"], _gateway.Calls);
        Assert.Equal(isWaiting, _records.FindOpen(App) is not null);
    }

    [Theory]
    [InlineData(1, "stop db", 0)]
    [InlineData(0, "", 1)]
    public async Task Containers_of_wsl_are_asked_only_while_they_are_on(long memory, string expected, int left)
    {
        _records.Save(App, new([new("db", ContainerEngine.Wsl)], [], false));
        _vm.Current = On() with { ContainerMemoryBytes = 1 };
        await OpenAsync(App);
        _gateway.Running.Clear();
        _gateway.Calls.Clear();
        _vm.Current = On() with { ContainerMemoryBytes = memory };
        _watcher.Tick();
        await _sessions.CloseAsync(App);
        Assert.Equal(expected, string.Join(',', Changes));
        Assert.Equal(left, _engine.Running.Count());
    }

    [Fact]
    public async Task A_stopped_distribution_starts_before_the_first_step()
    {
        _gateway.Running.Clear();
        Define(App, [], ["npm run web"]);
        await OpenAsync(App);
        Assert.Equal(["start Ubuntu", "run npm run web", "editor"], Changes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_session_ends_with_wsl_and_can_be_opened_again(bool isOnAgain)
    {
        Define(App, ["db"], []);
        await OpenAsync(App);
        _engine.StopOutside("db");
        _clock.Now += TimeSpan.FromHours(1);
        _vm.Current = isOnAgain ? On() with { StartedAt = _clock.Now.AddMinutes(-1).LocalDateTime } : VmSample.Off;
        _watcher.Tick();
        Assert.Null(_records.FindOpen(App));

        _vm.Current = On();
        await OpenAsync(App);
        Assert.NotNull(_records.FindOpen(App));
        Assert.Equal(["db"], _engine.Running);
    }

    [Theory]
    [InlineData(ContainerEngine.Wsl, 1, true)]
    [InlineData(ContainerEngine.Wsl, 0, false)]
    [InlineData(ContainerEngine.Docker, 1, false)]
    public async Task Only_a_session_with_containers_of_wsl_goes_on_without_the_distributions(ContainerEngine engine, long memory, bool isOpen)
    {
        _records.Save(App, new([new("db", engine)], [], false));
        await OpenAsync(App);
        _vm.Current = VmSample.Off with { ContainerMemoryBytes = memory };
        _watcher.Tick();
        Assert.Equal(isOpen, _records.FindOpen(App) is not null);
        Assert.Equal(isOpen ? [App] : [], _records.ListOpen().Select(o => o.Place));
        await _sessions.CloseAsync(App);
        Assert.Equal(isOpen ? [] : ["db"], _engine.Running);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_session_that_waited_for_wsl_to_start_is_open(bool isIncomplete)
    {
        _vm.Current = VmSample.Off;
        _watcher.Tick();
        _gateway.Running.Clear();
        var held = _engine.Held["start db"] = new();
        if (isIncomplete) _engine.Failing.Add("start cache");
        Define(App, ["db", "cache"], []);
        var opening = _sessions.OpenAsync(App);
        _vm.Current = new(true, 1, 1, _clock.Now.AddMinutes(1).LocalDateTime);
        _clock.Now += TimeSpan.FromMinutes(2);
        held.SetResult();

        if (isIncomplete) await Assert.ThrowsAsync<SessionStepException>(() => opening);
        else await opening;
        Assert.Equal(!isIncomplete, _records.FindOpen(App)?.IsComplete);
    }

    [Fact]
    public async Task Commands_opened_outside_the_app_are_told_instead_of_stopped()
    {
        _terminal.IsOutside = true;
        Define(App, ["db"], ["npm run web"]);
        await OpenAsync(App);
        Assert.True(_sessions.MayBeRunning(_records.FindOpen(App)!.Commands.Single()));
        _gateway.Calls.Clear();
        Assert.Equal(["npm run web"], (await _sessions.CloseAsync(App)).Commands);
        Assert.Equal(["stop db"], Changes);
        Assert.Equal("Ubuntu: db", _audit.Entries[0].Detail);
    }

    [Fact]
    public async Task Commands_opened_outside_the_app_are_not_said_to_be_running()
    {
        _terminal.IsOutside = true;
        Define(App, ["db"], ["npm run web"]);
        _openEditor = _ => throw new ProgramNotFoundException("Zed");
        Assert.Equal(["db"], (await Assert.ThrowsAsync<SessionStepException>(() => OpenAsync(App))).Running);
        Assert.Equal(["npm run web"], (await _sessions.CloseAsync(App)).Commands);
    }

    [Fact]
    public async Task Reading_the_distribution_keeps_the_sessions_and_deleting_it_removes_them()
    {
        Define(App, ["db"], []);
        await OpenAsync(App);
        await new WorkspaceService(new PresentationTests.EmptyWorkspaceGateway(), _settings, _audit, _clock).RefreshAsync("Ubuntu");
        _settings.Current.RestorePreferences();
        Assert.NotNull(_records.Find(App));
        Assert.NotNull(_records.FindOpen(App));

        _settings.Current.Forget("Ubuntu");
        Assert.Null(_records.Find(App));
        Assert.Null(_records.FindOpen(App));
    }

    [Fact]
    public async Task Removing_the_setup_of_an_open_session_still_lets_it_close()
    {
        Define(App, ["db"], []);
        await OpenAsync(App);
        _records.Remove(App);
        await _sessions.CloseAsync(App);
        Assert.Empty(_engine.Running);
    }

    [Fact]
    public async Task Each_session_opened_or_closed_is_one_entry_of_the_audit()
    {
        _gateway.Running.Clear();
        Define(App, ["db"], ["npm run web"]);
        await OpenAsync(App);
        await _sessions.CloseAsync(App);
        Assert.Equal([(AuditAction.SessionClosed, "app", "Ubuntu: db, npm run web"), (AuditAction.SessionOpened, "app", "Ubuntu: db, npm run web")], _audit.Entries.Select(e => (e.Action, e.Target, e.Detail)));
    }

    [Fact]
    public async Task The_audit_of_a_close_does_not_list_the_containers_left_on()
    {
        await OpenBothAsync("db", "cache");
        _engine.StopOutside("cache");
        _engine.StartOutside("cache");
        await _sessions.CloseAsync(App);
        Assert.Equal($"Ubuntu: {App.Directory}", _audit.Entries[0].Detail);
        await _sessions.CloseAsync(Site);
        Assert.Equal("Ubuntu: db", _audit.Entries[0].Detail);
    }

    [Fact]
    public void Commands_are_written_one_per_line() =>
        Assert.Equal(["docker compose up -d", "npm run web"], WorkSession.ReadCommands("docker compose up -d\r\n\r\n  npm run web  \n"));

    private async Task OpenBothAsync(params string[] containers)
    {
        foreach (var place in new[] { App, Site })
        {
            Define(place, containers, []);
            await OpenAsync(place);
        }
    }

    private async Task OpenWithDebianAsync(string? startId)
    {
        Define(App, ["db"], []);
        await OpenAsync(App);
        _settings.Current.GetPreferences(InDebian.Distribution).OpenSessions[InDebian.Directory] = new(_clock.Now)
        {
            Containers = [new(new("db"), startId, ContainerOrigin.AlreadyOn)],
        };
    }

    private ContainerOrigin OriginOfDb(SessionPlace place) => _records.FindOpen(place)!.Containers.Single(c => c.Container.Name == "db").Origin;

    private async Task AssertLeftAsUnknownAsync()
    {
        Assert.Equal([new LeftContainer("db", LeftReason.NotKnown)], (await _sessions.CloseAsync(App)).Containers);
        Assert.Equal(["db"], _engine.Running);
        Assert.Null(_records.FindOpen(App));
    }

    private VmSample On() => new(true, 1, 1, _clock.Now.AddHours(-1).LocalDateTime);

    private void Define(SessionPlace place, string[] containers, string[] commands) =>
        _records.Save(place, new([.. containers.Select(c => new ContainerReference(c))], commands, OpensEditor: true));

    private Task OpenAsync(SessionPlace place) => _clock.FinishAsync(_sessions.OpenAsync(place), WorkSessionService.CommandTrial);

    private void RestartApp()
    {
        _settings = new(new JsonSettingsStore(_folder));
        _terminal = new(_gateway.Calls);
        _gateway.Calls.Clear();
        Start();
    }

    private void Start()
    {
        _audit = new(new FakeAuditStore(), _settings, _clock);
        _watcher = new(_vm, new FixedLimits(), _settings, _clock);
        _watcher.Tick();
        _records = new(_settings, _watcher);
        var distributions = new DistributionService(_gateway, new FakeDiskSpace(1), new FakeVirtualDisk([]), new FakeMaintenanceGateway([]), _settings, _audit, _clock);
        var desktop = new PresentationTests.FakeDesktop { OnEditor = directory => _openEditor(directory) };
        _sessions = new(_records, _engine, _terminal, desktop, distributions, _watcher, _audit, _clock);
    }

    private sealed class BreakableStore(ISettingsStore store) : ISettingsStore
    {
        public Exception? Failure { get; set; }
        public UserSettings Current => store.Current;

        public void Save()
        {
            if (Failure is not null) throw Failure;
            store.Save();
        }
    }
}
