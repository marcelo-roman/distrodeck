using System.Text;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Terminals;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Presentation.Audit;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Terminals;
using Distrodeck.Presentation.Tools;

namespace Distrodeck.Tests;

public sealed class TerminalTests
{
    private readonly FakeTerminalHost _host = new();
    private readonly FakeTerminalLooks _looks = new();
    private readonly FakeSettingsStore _settings = new();
    private readonly PresentationTests.FakeDialogs _dialogs = new();
    private readonly PresentationTests.FakeDesktop _desktop = new();
    private readonly FakeTextFiles _files = new();
    private readonly Notifier _notifier = new();
    private readonly AuditTrail _audit;
    private readonly WorkspaceService _workspaces;
    private readonly TerminalPanelViewModel _panel;

    public TerminalTests()
    {
        _audit = new(new FakeAuditStore(), _settings, TimeProvider.System);
        _workspaces = new(new PresentationTests.EmptyWorkspaceGateway(), _settings, _audit, TimeProvider.System);
        List<string> calls = [];
        var distributions = new DistributionService(
            new FakeDistributionGateway(Fakes.Distribution("Ubuntu", isDefault: true)), new FakeDiskSpace(1), new FakeVirtualDisk(calls), new FakeMaintenanceGateway(calls), _settings, _audit, TimeProvider.System);
        var session = new DistributionSession(distributions, _workspaces, new VmWatcher(new PresentationTests.FakeVm(), new FixedLimits(), _settings, TimeProvider.System), new(new FakeProbe(), TimeProvider.System), _settings, _dialogs, _notifier);
        var commands = new CommandService([new FakeLauncher(), new FakeLauncher(CommandTarget.Root), new FakeLauncher(CommandTarget.Windows)], _settings);
        _panel = new(_host, _looks, commands, session, _settings, _desktop, _dialogs, new PresentationTests.FakeClipboard(), _files, _notifier);
    }

    [Fact]
    public void Each_tab_follows_the_terminal_of_its_distribution_until_the_person_chooses()
    {
        _looks.Looks["Ubuntu"] = new() { FontFace = "Fira Code", FontPixels = 20, HistoryLines = 500 };
        var tab = _panel.Run("Ubuntu", "Ubuntu", [TerminalStep.Shell]);
        Assert.Equal(_looks.Looks["Ubuntu"], _panel.FindLook(tab));
        Assert.Equal(new TerminalLook(), _panel.FindLook(_panel.Run("Debian", "Debian", [TerminalStep.Shell])));

        (_settings.Current.TerminalTextSize, _settings.Current.TerminalLinesKept) = (18, 50_000);
        Assert.Equal(_looks.Looks["Ubuntu"] with { FontPixels = 18, HistoryLines = 50_000 }, _panel.FindLook(tab));
    }

    [Fact]
    public async Task Steps_run_in_order_and_stop_at_the_first_failure()
    {
        var tab = _panel.Run("Install", "Ubuntu", [new("a", CommandTarget.Root), new("b"), new("c")]);
        _host.Last.Exit(0);
        await WaitForAsync(() => _host.Started.Count == 2);
        Assert.Equal(["Root Ubuntu a", "Linux Ubuntu b"], _host.Started.Select(p => p.CommandLine));
        _host.Last.Exit(3);
        Assert.Equal(2, _host.Started.Count);
        Assert.Equal((TerminalState.Failed, 3), (await tab.Completion, tab.ExitCode));
    }

    [Fact]
    public async Task Stopping_a_job_asks_first()
    {
        var tab = _panel.Run("Install", "Ubuntu", [new("a")], isJob: true);
        Assert.True(_panel.HasJobs);
        _dialogs.Accepts = false;
        _panel.StopSelectedCommand.Execute(null);
        _panel.CloseCommand.Execute(tab);
        Assert.True(tab.IsRunning);
        Assert.Same(tab, Assert.Single(_panel.Sessions));

        _dialogs.Accepts = true;
        _panel.StopSelectedCommand.Execute(null);
        Assert.Equal(TerminalState.Stopped, await tab.Completion);
        Assert.True(_host.Last.IsDisposed);
        Assert.False(_panel.HasJobs);
    }

    [Fact]
    public async Task Finished_shell_closes_and_finished_command_stays_to_be_read()
    {
        _panel.Run("Ubuntu", "Ubuntu", [TerminalStep.Shell]);
        _host.Last.Exit(0);
        await WaitForAsync(() => !_panel.IsOpen);
        Assert.Empty(_panel.Sessions);

        var tab = _panel.Run("top", "Ubuntu", [new("top")]);
        _host.Last.Exit(0);
        await tab.Completion;
        Assert.Same(tab, Assert.Single(_panel.Sessions));
        Assert.True(_panel.IsOpen);
    }

    [Fact]
    public void Open_log_is_shown_again_instead_of_twice()
    {
        _panel.ShowLog("System", "Ubuntu", "journalctl -f");
        _panel.Run("top", "Ubuntu", [new("top")]);
        _panel.ShowLog("System", "Ubuntu", "journalctl -f");
        Assert.Equal(2, _host.Started.Count);
        Assert.Equal("System", _panel.Selected?.Title);
    }

    [Fact]
    public async Task Nothing_is_typed_in_a_program_that_ended()
    {
        var tab = _panel.Run("top", "Ubuntu", [new("top")]);
        tab.Write("q");
        _host.Last.Exit(0);
        await tab.Completion;
        tab.Write("x");
        Assert.Equal("q", _host.Last.Typed);
    }

    [Theory]
    [InlineData("https://example.com/a", 1)]
    [InlineData("file:///C:/Windows/System32/calc.exe", 0)]
    [InlineData("ms-settings:", 0)]
    [InlineData("nonsense", 0)]
    public void Only_web_links_are_opened(string address, int expected)
    {
        _panel.OpenLink(address);
        Assert.Equal(expected, _desktop.Addresses.Count);
    }

    [Fact]
    public async Task Tools_are_installed_one_at_a_time_and_a_failure_does_not_stop_the_next()
    {
        var jobs = new ToolJobs(_panel, _workspaces, _audit, _notifier);
        var finished = new TaskCompletionSource();
        jobs.Finished += (_, _) => finished.TrySetResult();
        jobs.Add(CreateJob("go"), CreateJob("node"), CreateJob("go"));
        Assert.Equal((ToolJobState.Running, ToolJobState.Waiting), (jobs.Find("go"), jobs.Find("node")));
        Assert.Single(_host.Started);

        _host.Last.Exit(1);
        await WaitForAsync(() => _host.Started.Count == 2);
        _host.Last.Exit(0);
        await finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.False(jobs.IsBusy);
        Assert.Equal([("node", AuditOutcome.Succeeded), ("go", AuditOutcome.Failed)], _audit.Entries.Select(e => (e.Target, e.Outcome)));
    }

    [Fact]
    public void Transcript_keeps_the_end_and_each_reader_its_position()
    {
        var transcript = new TerminalTranscript(capacity: 16);
        var position = 0L;
        transcript.Append("one\n"u8);
        Assert.Equal(("one\n", false), Read(transcript, ref position));
        Assert.Equal(("", false), Read(transcript, ref position));

        for (var i = 0; i < 9; i++) transcript.Append(Encoding.UTF8.GetBytes($"line{i}\n"));
        var (text, skipped) = Read(transcript, ref position);
        Assert.True(skipped);
        Assert.StartsWith("line", text);
        Assert.EndsWith("line8\n", text);
    }

    [Theory]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData("-x", "\"'-x\"")]
    [InlineData("say \"hi\"", "\"say \"\"hi\"\"\"")]
    public void Exported_history_cannot_run_formulas(string detail, string expected) =>
        Assert.Contains(expected, AuditCsv.Write([new(DateTimeOffset.UnixEpoch, AuditAction.CommandRun, "x", Detail: detail)]));

    private static ToolJob CreateJob(string tool) => new(tool, tool, "Ubuntu", [new($"install {tool}")], AuditAction.ToolInstalled, tool);

    private static (string Text, bool Skipped) Read(TerminalTranscript transcript, ref long position)
    {
        var (data, skipped) = transcript.Read(ref position);
        return (Encoding.UTF8.GetString(data), skipped);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        for (var i = 0; i < 500 && !condition(); i++) await Task.Delay(10);
        Assert.True(condition());
    }
}
