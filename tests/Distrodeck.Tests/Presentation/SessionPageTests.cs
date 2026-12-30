using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Sessions;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Sessions;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Sessions;
using Distrodeck.Presentation.Terminals;
using Distrodeck.Presentation.Workspaces;

namespace Distrodeck.Tests;

public sealed class SessionPageTests
{
    private static readonly SessionPlace App = new("Ubuntu", "/home/ana/projects/app");

    private readonly FakeDistributionGateway _gateway = new(Fakes.Distribution("Ubuntu", isDefault: true));
    private readonly PresentationTests.FakeDialogs _dialogs = new();
    private readonly PresentationTests.FakeVm _vm = new();
    private readonly PresentationTests.FakeDesktop _desktop = new();
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeTerminalHost _host = new();
    private readonly FakeLauncher _launcher = new();
    private readonly FakeClock _clock = new();
    private readonly Notifier _notifier = new();
    private readonly FakeContainerEngine _engine;
    private readonly AuditTrail _audit;
    private readonly VmWatcher _watcher;
    private readonly DistributionSession _session;
    private readonly TerminalPanelViewModel _panel;
    private readonly SessionTerminal _terminal;
    private readonly SessionRecords _records;
    private readonly ProjectsViewModel _page;

    public SessionPageTests()
    {
        _engine = new(_gateway.Calls);
        _audit = new(new FakeAuditStore(), _settings, _clock);
        _watcher = new(_vm, new FixedLimits(), _settings, _clock);
        var distributions = new DistributionService(_gateway, new FakeDiskSpace(1), new FakeVirtualDisk([]), new FakeMaintenanceGateway([]), _settings, _audit, _clock);
        var workspaces = new WorkspaceService(new PresentationTests.EmptyWorkspaceGateway(), _settings, _audit, _clock);
        _session = new(distributions, workspaces, _watcher, new(new FakeProbe(), _clock), _settings, _dialogs, _notifier);
        var commands = new CommandService([_launcher, new FakeLauncher(CommandTarget.Root), new FakeLauncher(CommandTarget.Windows)], _settings);
        _panel = new(_host, new FakeTerminalLooks(), commands, _session, _settings, _desktop, _dialogs, new PresentationTests.FakeClipboard(), new FakeTextFiles(), _notifier);
        var runner = new CommandRunner(commands, _session, _panel, _audit, _settings, _notifier);
        _terminal = new(_panel, commands, runner, _settings);
        _records = new(_settings, _watcher);
        var service = new WorkSessionService(_records, _engine, _terminal, _desktop, distributions, _watcher, _audit, _clock);
        var actions = new SessionActions(service, _records, new(_engine, _watcher, _dialogs, _settings, _notifier), _session, _dialogs, _notifier);
        _page = new(_session, workspaces, _settings, runner, actions, _desktop, _dialogs, new PresentationTests.FakeClipboard(), _notifier, _clock);
        _settings.Current.RunsCommandsInside = true;
        var workspace = _settings.Current.GetWorkspace("Ubuntu");
        (workspace.Home, workspace.Projects) = ("/home/ana", [new("app", "main"), new("site", "main")]);
    }

    private RowViewModel Row => RowOf("app");

    [Fact]
    public async Task A_session_is_set_up_with_what_was_chosen()
    {
        await OpenPageAsync();
        Assert.DoesNotContain(Row.Actions, a => a.Label == Strings.OpenSession);
        _dialogs.Answers = ["", FormField.WriteSwitch(true), "docker compose up -d\r\nnpm run web", ""];
        await PressAsync(Row.MoreActions, Strings.ConfigureSession);

        var session = _records.Find(App)!;
        Assert.Equal([new ContainerReference("cache")], session.Containers);
        Assert.Equal(["docker compose up -d", "npm run web"], session.Commands);
        Assert.False(session.OpensEditor);
        Assert.Contains(Row.Actions, a => a.Label == Strings.OpenSession);
        Assert.Null(_records.Find(App with { Directory = "/home/ana/projects/site" }));
    }

    [Fact]
    public async Task A_session_without_steps_is_refused()
    {
        await OpenPageAsync();
        _dialogs.Answers = ["", "", " \r\n ", ""];
        await PressAsync(Row.MoreActions, Strings.ConfigureSession);
        Assert.Null(_records.Find(App));
        Assert.Equal(Strings.SessionEmpty, _dialogs.LastForm!.Validate(new(_dialogs.Answers, false)));
    }

    [Fact]
    public async Task The_form_keeps_the_chosen_containers_when_the_engine_does_not_answer()
    {
        await OpenPageAsync();
        _records.Save(App, new([new("old")], ["npm run web"], false));
        _page.Refresh();
        _engine.IsDown = true;
        await PressAsync(Row.MoreActions, Strings.ConfigureSession);
        Assert.Equal([Strings.ContainerName.With("old")], _dialogs.LastForm!.Fields.Where(f => FormField.ReadSwitch(f.Value)).Select(f => f.Label));
        Assert.Contains(Strings.DockerUnavailable.With("Ubuntu"), _dialogs.LastForm.Message);
        Assert.Equal("npm run web", _dialogs.LastForm.Fields.Single(f => f.IsMultiline).Value);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task The_form_tells_when_close_cannot_stop_the_commands(bool runsInside, bool isTold)
    {
        await OpenPageAsync();
        _settings.Current.RunsCommandsInside = runsInside;
        await PressAsync(Row.MoreActions, Strings.ConfigureSession);
        Assert.Equal(isTold, _dialogs.LastForm!.Message!.Contains(Strings.SessionOutsideMessage));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("pt-BR")]
    public void The_form_tells_what_happens_to_the_containers_that_a_command_creates(string language) =>
        Assert.Contains("docker compose up -d", Strings.ResourceManager.GetString(nameof(Strings.SessionMessage), new(language)));

    [Fact]
    public async Task Close_tells_the_containers_that_it_left_without_a_reason_it_does_not_know()
    {
        _engine.TellsStarts = false;
        _records.Save(App, new([new("db")], [], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.Equal($"{Strings.SessionClosed.With("app")} {Strings.SessionLeftNotKnown.With("db")}", _notifier.Current?.Text);
    }

    [Fact]
    public async Task The_row_does_not_list_a_container_that_ended_right_after_starting()
    {
        _engine.EndAtOnce.Add("db");
        _records.Save(App, new([new("db"), new("cache")], [], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        Assert.Equal($"{Strings.SessionIsOpen}. {Strings.SessionStarted.With("cache")}", Row.Description);
    }

    [Fact]
    public async Task The_rows_and_the_notice_tell_who_stops_a_shared_container()
    {
        var site = App with { Directory = "/home/ana/projects/site" };
        _records.Save(App, new([new("db")], [], false));
        _records.Save(site, new([new("db")], [], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        await PressAsync(RowOf("site").Actions, Strings.OpenSession);
        Assert.Equal(Strings.SessionIsOpen, RowOf("site").Description);

        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.Equal($"{Strings.SessionClosed.With("app")} {Strings.SessionLeftInUse.With("db")}", _notifier.Current?.Text);
        Assert.Equal($"{Strings.SessionIsOpen}. {Strings.SessionReceived.With("db")}", RowOf("site").Description);
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 1)]
    public async Task Opening_on_a_stopped_distribution_asks_first(bool isAccepted, int started)
    {
        _records.Save(App, new([new("db")], [], false));
        await OpenPageAsync(isOn: false);
        _dialogs.Accepts = isAccepted;
        await PressAsync(Row.Actions, Strings.OpenSession);
        Assert.Equal(1, _dialogs.Asked);
        Assert.Equal(started, _gateway.Calls.Count(c => c == "start Ubuntu"));
        Assert.Equal(started, _engine.Running.Count());
    }

    [Fact]
    public async Task Opening_on_a_running_distribution_does_not_ask()
    {
        _records.Save(App, new([new("db")], [], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        Assert.Equal(0, _dialogs.Asked);
        Assert.Equal(["db"], _engine.Running);
        Assert.Equal($"{Strings.SessionIsOpen}. {Strings.SessionStarted.With("db")}", Row.Description);
        Assert.DoesNotContain(Row.Actions, a => a.Label == Strings.OpenSession);
    }

    [Fact]
    public async Task Closing_on_a_stopped_distribution_neither_asks_nor_starts_it()
    {
        _records.Save(App, new([new("db")], [], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        _gateway.Running.Clear();
        _gateway.Calls.Clear();
        await _session.RefreshAsync();
        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.Equal(0, _dialogs.Asked);
        Assert.All(_gateway.Calls, c => Assert.Equal("running", c));
        Assert.Contains(Row.Actions, a => a.Label == Strings.OpenSession);
    }

    [Fact]
    public async Task The_row_shows_the_progress_and_a_second_click_does_nothing()
    {
        _records.Save(App, new([], ["npm run web"], false));
        await OpenPageAsync();
        var open = Find(Row.Actions, Strings.OpenSession);
        var opening = open.ExecuteAsync(null);
        Assert.Equal(Strings.OpeningSession, Row.Progress);
        await open.ExecuteAsync(null);

        await _clock.FinishAsync(opening, WorkSessionService.CommandTrial);
        Assert.Single(_host.Started);
        Assert.Null(Row.Progress);
        Assert.Equal($"{Strings.SessionIsOpen}. {Strings.SessionStarted.With("npm run web")}", Row.Description);
    }

    [Fact]
    public async Task A_step_that_fails_is_shown_with_what_is_running()
    {
        _records.Save(App, new([new("db"), new("cache")], [], true));
        _engine.Failing.Add("start cache");
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        Assert.Equal($"{Strings.SessionStepFailed.With("cache", Strings.ErrorGeneric.With("start cache failed"))}\n{Strings.RunningNow.With("db")}", _notifier.Current?.Text);
        Assert.Equal($"{Strings.SessionIsIncomplete}. {Strings.SessionStarted.With("db")}", Row.Description);
        Assert.Contains(Row.Actions, a => a.Label == Strings.CloseSession);
    }

    [Fact]
    public async Task The_page_follows_a_command_that_ends()
    {
        _records.Save(App, new([], ["npm run web"], false));
        await OpenPageAsync();
        await OpenSessionAsync();
        var row = Row;
        _page.OnSampled(true);
        Assert.Same(row, Row);

        await ExitAsync(1);
        _page.OnSampled(true);
        Assert.Equal(Strings.SessionIsOpen, Row.Description);
    }

    [Fact]
    public async Task Commands_in_an_outside_terminal_are_marked_and_told_on_close()
    {
        _settings.Current.RunsCommandsInside = false;
        _records.Save(App, new([], ["npm run web"], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        Assert.Equal(["Ubuntu: cd '/home/ana/projects/app' && npm run web"], _launcher.Launched);
        Assert.Contains(Strings.InYourTerminal.With("npm run web"), Row.Description);

        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.Equal($"{Strings.SessionClosed.With("app")} {Strings.SessionKeptCommands.With("npm run web")}", _notifier.Current?.Text);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_open_session_of_a_repository_that_is_gone_can_still_be_closed(bool isRenamed)
    {
        _records.Save(App, new([new("db")], [], false));
        await OpenPageAsync();
        await PressAsync(Row.Actions, Strings.OpenSession);
        _settings.Current.GetWorkspace("Ubuntu").Projects = isRenamed ? [new("renamed", "main")] : [];
        _page.Refresh();
        Assert.Equal([Strings.CloseSession], Row.Actions.Select(a => a.Label));

        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.Empty(_engine.Running);
        Assert.DoesNotContain(_page.Rows, r => r.Name == "app");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Removing_a_session_asks_first(bool isAccepted)
    {
        _records.Save(App, new([new("db")], [], false));
        await OpenPageAsync();
        _dialogs.Accepts = isAccepted;
        await PressAsync(Row.MoreActions, Strings.RemoveSession);
        Assert.Equal(1, _dialogs.Asked);
        Assert.Equal(isAccepted, _records.Find(App) is null);
    }

    [Fact]
    public async Task Close_stops_the_tab_of_the_session_and_not_the_one_that_was_run_again()
    {
        _records.Save(App, new([], ["npm run web"], false));
        await OpenPageAsync();
        await OpenSessionAsync();
        await ExitAsync(1);
        _panel.Sessions.Single().Repeat!();
        Assert.Equal(2, _host.Started.Count);

        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.False(_host.Last.IsDisposed);
    }

    [Fact]
    public async Task Close_stops_the_tab_of_a_command_that_is_running()
    {
        _records.Save(App, new([], ["npm run web"], false));
        await OpenPageAsync();
        await OpenSessionAsync();
        Assert.Contains("npm run web", _host.Last.CommandLine);
        await PressAsync(Row.Actions, Strings.CloseSession);
        Assert.True(_host.Last.IsDisposed);
    }

    [Theory]
    [InlineData("Ubuntu", "npm run web", true)]
    [InlineData("Ubuntu", "npm run api", false)]
    [InlineData("Debian", "npm run web", false)]
    public async Task A_command_is_already_running_only_in_the_same_distribution(string distribution, string command, bool isRunning)
    {
        await OpenPageAsync();
        _panel.Run("web", "Ubuntu", [new("npm run web")]);
        Assert.Equal(isRunning, _terminal.IsRunning(distribution, command));
        await ExitAsync(0);
        Assert.False(_terminal.IsRunning(distribution, command));
    }

    private RowViewModel RowOf(string name) => _page.Rows.Single(r => r.Name == name);

    private async Task OpenPageAsync(bool isOn = true)
    {
        if (isOn)
        {
            _vm.Current = new(true, 0, 1, _clock.Now.AddHours(-1).LocalDateTime);
            _gateway.Running.Add("Ubuntu");
            _watcher.Tick();
        }

        await _session.RefreshAsync();
        _page.Refresh();
        _gateway.Calls.Clear();
    }

    private Task OpenSessionAsync() => _clock.FinishAsync(PressAsync(Row.Actions, Strings.OpenSession), WorkSessionService.CommandTrial);

    // The tab hears of the end through the synchronization context, which does not answer at once.
    private Task ExitAsync(int code)
    {
        _host.Last.Exit(code);
        return _panel.Sessions[^1].Completion;
    }

    private static IAsyncRelayCommand Find(IEnumerable<ActionViewModel> actions, string label) => (IAsyncRelayCommand)actions.Single(a => a.Label == label).Command;

    private static Task PressAsync(IEnumerable<ActionViewModel> actions, string label)
    {
        var command = actions.Single(a => a.Label == label).Command;
        if (command is IAsyncRelayCommand slow) return slow.ExecuteAsync(null);
        command.Execute(null);
        return Task.CompletedTask;
    }
}
