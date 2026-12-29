using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Snapshots;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Snapshots;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Infrastructure.Wsl;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Snapshots;

namespace Distrodeck.Tests;

public class SnapshotTests
{
    private const string Folder = @"D:\copies";

    private readonly FakeSettingsStore _settings = new();
    private readonly FakeSnapshotGateway _gateway = new();
    private readonly FakeSecrets _secrets = new();
    private readonly FakeClock _clock = new();
    private readonly SnapshotService _service;

    private AuditTrail Audit => new(new FakeAuditStore(), _settings, _clock);

    public SnapshotTests() => _service = new(_gateway, _secrets, _settings, Audit, _clock);

    [Fact]
    public async Task Failed_connection_keeps_the_previous_settings()
    {
        await _service.ConnectAsync("Ubuntu", new(Folder, "password-1"), 1, true);
        _gateway.Failure = SnapshotFailure.WrongPassword;
        await Assert.ThrowsAsync<SnapshotException>(() => _service.ConnectAsync("Debian", new(@"E:\copies", "password-2"), 7, false));
        Assert.Equal(("Ubuntu", Folder, "password-1", true), (_service.Plan.Distribution, _service.Plan.Folder, _service.Password, _service.Plan.IsEnabled));
    }

    [Fact]
    public async Task Copies_are_checked_once_a_week_and_again_after_changing_the_destination()
    {
        await _service.ConnectAsync("Ubuntu", new(Folder, "password-1"), 1, true);
        for (var day = 0; day < 8; day++)
        {
            await _service.CreateAsync(new Progress<SnapshotProgress>());
            await _service.MaintainIfDueAsync();
            Assert.False(_service.IsDue);
            _clock.Now += TimeSpan.FromDays(1);
            Assert.True(_service.IsDue);
        }

        Assert.Equal(2, _gateway.Calls.Count(c => c == "maintain"));
        await _service.ConnectAsync("Ubuntu", new(@"E:\copies", "password-1"), 1, true);
        Assert.Null(_service.Plan.LastCheckAt);
    }

    [Theory]
    [InlineData(0, "0 KB")]
    [InlineData(5, "1 KB")]
    [InlineData(2048, "2 KB")]
    [InlineData(3 << 20, "3 MB")]
    public void Small_sizes_are_not_shown_as_zero(long bytes, string text) => Assert.Equal(text, Presentation.Common.Formatting.ToSize(bytes));

    [Fact]
    public void Passwords_are_long_and_never_repeat()
    {
        var passwords = Enumerable.Range(0, 100).Select(_ => SnapshotService.CreatePassword()).ToList();
        Assert.Equal(100, passwords.Distinct().Count());
        Assert.All(passwords, p => Assert.Matches("^([a-z2-9]{5}-){4}[a-z2-9]{5}$", p));
    }

    [Fact]
    public void Output_of_a_copy_is_read()
    {
        var progress = new ListProgress();
        var reader = new SnapshotParser.CopyReader(progress);
        foreach (var line in new[]
        {
            "skipped\tredis", "skipped\tredis",
            """{"message_type":"status","percent_done":0.25,"total_files":4,"total_bytes":400,"bytes_done":100}""",
            """{"message_type":"status","percent_done":0}""", "not json", "{broken",
            """{"message_type":"summary","data_added":900,"data_added_packed":300,"snapshot_id":"x"}""", "partial",
        }) reader.Read(line);
        Assert.Equal([new(0.25, 100, 400), new(0, 0, 0)], progress.Reports);
        Assert.Equal(300, reader.Result.AddedBytes);
        Assert.True(reader.Result.HasUnreadFiles);
        Assert.Equal(["redis"], reader.Result.SkippedContainers);
    }

    [Fact]
    public void Folder_is_not_listed_inside_itself()
    {
        const string output = """
            {"struct_type":"snapshot","id":"x","paths":["/home/me"]}
            {"name":"me","type":"dir","path":"/home/me","struct_type":"node"}
            {"name":"b.txt","type":"file","path":"/home/me/b.txt","size":5,"struct_type":"node"}
            {"name":"a","type":"dir","path":"/home/me/a","struct_type":"node"}
            {"name":"x","type":"file","path":"/home/me2/x","struct_type":"node"}
            """;
        Assert.Equal([new("/home/me/a", true, 0), new("/home/me/b.txt", false, 5)], SnapshotParser.Entries(output, "/home/me"));
    }

    [Theory]
    [InlineData("noise\ndistrodeck:WrongPassword\n", SnapshotFailure.WrongPassword)]
    [InlineData("Fatal: x\ndistrodeck:Locked", SnapshotFailure.Locked)]
    public void Known_failures_are_recognized(string error, SnapshotFailure failure) =>
        Assert.Equal(failure, Assert.IsType<SnapshotException>(SnapshotParser.Failure(error)).Failure);

    [Fact]
    public void Other_failures_keep_the_message_of_restic()
    {
        Assert.Equal("no route", SnapshotParser.Failure("""{"message_type":"exit_error","code":1,"message":"no route"}""").Message);
        Assert.Equal("Fatal: x", SnapshotParser.Failure("a\nFatal: x\n").Message);
    }

    [Fact]
    public void Script_never_contains_the_values_as_text()
    {
        var script = ShellScripts.Snapshot("snapshot-entries.sh", new("D:\\$(touch y)", "pass'word"), ("FOLDER", "/a'; rm -rf b"));
        foreach (var value in new[] { "$(touch y)", "pass'word", "rm -rf b" }) Assert.DoesNotContain(value, script);
    }

    [Fact]
    public async Task Setup_asks_everything_on_one_screen_and_needs_a_folder()
    {
        var (dialogs, notifier, watcher) = (new PresentationTests.FakeDialogs(), new Notifier(), new VmWatcher(new FakeVm { Current = new(true, 0, 1, default) }, new FixedLimits(), _settings, _clock));
        List<string> calls = [];
        var distributions = new DistributionService(new FakeDistributionGateway(Fakes.Distribution("Ubuntu")), new FakeDiskSpace(1), new FakeVirtualDisk(calls), new FakeMaintenanceGateway(calls), _settings, Audit, _clock);
        var session = new DistributionSession(distributions, new(new PresentationTests.EmptyWorkspaceGateway(), _settings, Audit, _clock), watcher, new(new FakeProbe(), _clock), _settings, dialogs, notifier);
        watcher.Tick();
        await session.RefreshAsync();
        var page = new SnapshotsViewModel(_service, new(_service, session, watcher, notifier, _clock), new(_service, session, dialogs, notifier), session, new PresentationTests.FakeDesktop(), dialogs, new PresentationTests.FakeClipboard(), notifier, _clock);
        page.Refresh();
        Assert.Empty(page.HeaderActions);
        Assert.Null(page.HeaderMainAction);

        dialogs.File = Folder;
        dialogs.Answers = ["", "Ubuntu", "", "password-1"];
        await ((IAsyncRelayCommand)page.EmptyState!.Action!.Command).ExecuteAsync(null);
        var folder = dialogs.LastForm!.Fields[0];
        Assert.Equal((Strings.SnapshotFolder, Folder), (folder.Label, folder.Browse!()));
        Assert.False(_service.IsConfigured);

        dialogs.Answers = [Folder, "Ubuntu", dialogs.LastForm.Fields[2].Value, "password-1"];
        await ((IAsyncRelayCommand)page.EmptyState!.Action!.Command).ExecuteAsync(null);
        Assert.Equal((true, Folder), (_service.IsConfigured, _service.Plan.Folder));
        Assert.Equal(2, page.HeaderActions.Count);
    }

    [Fact]
    public async Task Automatic_copy_runs_only_while_the_distribution_is_on_and_waits_after_a_failure()
    {
        var vm = new FakeVm();
        var distributions = new FakeDistributionGateway(Fakes.Distribution("Ubuntu"));
        var watcher = new VmWatcher(vm, new FixedLimits(), _settings, _clock);
        var notifier = new Notifier();
        List<string> calls = [];
        var service = new DistributionService(distributions, new FakeDiskSpace(1), new FakeVirtualDisk(calls), new FakeMaintenanceGateway(calls), _settings, Audit, _clock);
        var session = new DistributionSession(service, new(new PresentationTests.EmptyWorkspaceGateway(), _settings, Audit, _clock), watcher, new(new FakeProbe(), _clock), _settings, new PresentationTests.FakeDialogs(), notifier);
        var runner = new SnapshotRunner(_service, session, watcher, notifier, _clock);
        new BackgroundJobs(watcher, Audit, [runner]).Start();
        var announcements = 0;
        runner.Announced += (_, _) => announcements++;
        await _service.ConnectAsync("Ubuntu", new(Folder, "password-1"), 1, true);

        async Task TickAsync(TimeSpan time)
        {
            _clock.Now += time;
            watcher.Tick();
            await Task.Delay(20);
        }

        int Copies() => _gateway.Calls.Count(c => c == "create");
        await TickAsync(TimeSpan.FromHours(1));
        Assert.Equal(0, Copies());

        vm.Current = new(true, 0, 1, default);
        await TickAsync(TimeSpan.FromHours(1));
        Assert.Equal(0, Copies());

        distributions.Running.Add("Ubuntu");
        _gateway.Failure = SnapshotFailure.Locked;
        await TickAsync(TimeSpan.FromHours(1));
        await TickAsync(TimeSpan.FromMinutes(10));
        Assert.Equal((1, 1), (Copies(), announcements));

        _gateway.Failure = null;
        await TickAsync(TimeSpan.FromHours(4));
        await TickAsync(TimeSpan.FromHours(4));
        Assert.Equal((2, 1), (Copies(), announcements));
        Assert.False(runner.IsRunning);
    }

    private sealed class ListProgress : IProgress<SnapshotProgress>
    {
        public List<SnapshotProgress> Reports { get; } = [];
        public void Report(SnapshotProgress value) => Reports.Add(value);
    }

    private sealed class FakeVm : IVmMonitor
    {
        public VmSample Current { get; set; } = VmSample.Off;
        public VmSample Sample() => Current;
    }

    private sealed class FakeSecrets : ISecretStore
    {
        private readonly Dictionary<string, string> _values = [];
        public string? Get(string name) => _values.GetValueOrDefault(name);
        public void Set(string name, string value) => _values[name] = value;
    }

    private sealed class FakeSnapshotGateway : ISnapshotGateway
    {
        public List<string> Calls { get; } = [];
        public SnapshotFailure? Failure { get; set; }
        public Task PrepareAsync(string distribution) => Run("prepare");
        public Task ConnectAsync(string distribution, SnapshotAccess access) => Run("connect");
        public Task StopAsync(string distribution) => Run("stop");
        public Task MaintainAsync(string distribution, SnapshotAccess access) => Run("maintain");
        public Task<IReadOnlyList<Snapshot>> GetAllAsync(string distribution, SnapshotAccess access) => Task.FromResult<IReadOnlyList<Snapshot>>([]);
        public Task<IReadOnlyList<SnapshotEntry>> GetEntriesAsync(string distribution, SnapshotAccess access, string snapshotId, string folder) => Task.FromResult<IReadOnlyList<SnapshotEntry>>([]);
        public Task<string> RestoreAsync(string distribution, SnapshotAccess access, string snapshotId, SnapshotEntry entry, bool toOriginalPlace) => Task.FromResult("");

        public async Task<SnapshotResult> CreateAsync(string distribution, SnapshotAccess access, IProgress<SnapshotProgress> progress)
        {
            await Run("create");
            return new(1, false, []);
        }

        private Task Run(string call)
        {
            Calls.Add(call);
            return Failure is { } failure ? Task.FromException(new SnapshotException(failure)) : Task.CompletedTask;
        }
    }
}
