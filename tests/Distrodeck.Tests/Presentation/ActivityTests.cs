using System.Runtime.Versioning;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Infrastructure;
using Distrodeck.Presentation;
using Distrodeck.Presentation.Activity;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.Tests;

[SupportedOSPlatform("windows")]
public sealed class ActivityTests : IDisposable
{
    private const string Jest = "node /h/projects/app/node_modules/jest/bin/jest.js";

    private readonly FakeDistributionGateway _gateway = new(Fakes.Distribution("Ubuntu", isDefault: true), Fakes.Distribution("Debian"));
    private readonly PresentationTests.FakeDialogs _dialogs = new();
    private readonly PresentationTests.FakeVm _vm = new() { Current = new(true, 2, 8L << 30, new(2026, 12, 28, 9, 0, 0)) };
    private readonly FakeActivity _activity = new();
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeProbe _probe = new();
    private readonly FakeClock _clock = new();
    private readonly ServiceProvider _services;
    private readonly ShellViewModel _shell;
    private readonly ActivityViewModel _page;

    public ActivityTests()
    {
        _services = new ServiceCollection().AddApplication().AddInfrastructure().AddPresentation()
            .AddSingleton<IDialogService>(_dialogs)
            .AddSingleton<IAppHost, FakeAppHost>()
            .AddSingleton<IClipboard, PresentationTests.FakeClipboard>()
            .AddSingleton<IDesktop, PresentationTests.FakeDesktop>()
            .AddSingleton<IAuditStore, FakeAuditStore>()
            .AddSingleton<IDistributionGateway>(_gateway)
            .AddSingleton<IActivityGateway>(_activity)
            .AddSingleton<IWorkspaceGateway, PresentationTests.EmptyWorkspaceGateway>()
            .AddSingleton<IVmMonitor>(_vm)
            .AddSingleton<IVmConfiguration, FourProcessors>()
            .AddSingleton<ISettingsStore>(_settings)
            .AddSingleton<IWslProbe>(_probe)
            .AddSingleton<TimeProvider>(_clock)
            .BuildServiceProvider();
        var workspace = _settings.Current.GetWorkspace("Ubuntu");
        (workspace.Home, workspace.Projects, workspace.ReadAt) = ("/h", [new("app", "main") { Languages = ["TypeScript"] }], _clock.Now);
        _gateway.Running.Add("Ubuntu");
        _activity.Snapshot = new(
            [
                new(1, "MainThread", "h", 300 << 20, 1.5, "/h/projects/app", Jest), new(2, "MainThread", "h", 100 << 20, 0.5, "/h/projects/app/src", Jest),
                new(3, "postgres", "postgres", 200 << 20, 0, "/var/lib", "postgres: writer"),
            ],
            [new("db", 1L << 30, 0.1, Image: "postgres:16")]);
        _shell = _services.GetRequiredService<ShellViewModel>();
        _page = _shell.ActivityPage;
        _services.GetRequiredService<VmWatcher>().Tick();
    }

    private WslConnection Connection => _services.GetRequiredService<WslConnection>();
    private Notifier Notifier => _services.GetRequiredService<Notifier>();

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task Programs_have_friendly_names_and_their_share_of_the_processors()
    {
        await OpenAsync();
        var row = _page.Rows[0];
        Assert.Equal(("Jest", Logo.Jest, Strings.ProcessCount.With(2)), (row.Name, row.Logo, row.Description));
        Assert.Equal(["400 MB", "50%", "app"], row.Cells.Select(c => c.Text));
        Assert.Equal([1, 0.5], row.Cells.Take(2).Select(c => c.Share));
        Assert.Equal([2, 1, 1], _page.Tabs.Select(t => t.Count));

        _page.IsFilterOn = true;
        Assert.Equal(["PID 1", "PID 3", "PID 2"], _page.Rows.Select(r => r.Description));
    }

    [Fact]
    public async Task Search_finds_the_command_line_and_the_project()
    {
        await OpenAsync();
        _page.SearchText = "writer";
        Assert.Equal("PostgreSQL", Assert.Single(_page.Rows).Name);
        _page.SearchText = "app";
        Assert.Equal("Jest", Assert.Single(_page.Rows).Name);
    }

    [Fact]
    public async Task Each_tab_has_its_table()
    {
        await OpenAsync();
        _page.SelectTabCommand.Execute(_page.Tabs[1]);
        var project = Assert.Single(_page.Rows);
        Assert.Equal(("app", Logo.TypeScript, "2"), (project.Name, project.Logo, project.Cells[2].Text));
        Assert.Null(_page.FilterLabel);

        _page.SelectTabCommand.Execute(_page.Tabs[2]);
        var container = Assert.Single(_page.Rows);
        Assert.Equal(("db", Logo.PostgreSql), (container.Name, container.Logo));
        Assert.Equal([Strings.ShowLogs, Strings.Stop], container.Actions.Select(a => a.Label));
        Assert.Equal([false, false, true], _page.Tabs.Select(t => t.IsSelected));
    }

    [Fact]
    public async Task Ending_a_program_ends_all_of_its_processes_and_only_the_ones_of_the_user()
    {
        await OpenAsync();
        Assert.Empty(_page.Rows.Single(r => r.Name == "PostgreSQL").Actions);
        await ((IAsyncRelayCommand)_page.Rows[0].Actions[0].Command).ExecuteAsync(null);
        Assert.Contains("2", _dialogs.LastMessage);
        Assert.Equal(["1:MainThread", "2:MainThread"], _activity.Ended);
    }

    [Fact]
    public async Task Last_reading_stays_when_wsl_stops_responding_and_a_new_one_comes_when_it_is_back()
    {
        await OpenAsync();
        var readings = _activity.Readings;
        await GoSilentAsync();
        Assert.False(_shell.IsResponding);
        Assert.Equal(Strings.StatusSilent, _shell.Status);
        Assert.NotEmpty(_page.Rows);
        Assert.Equal(["Ubuntu", "Debian"], _shell.Session.All.Select(d => d.Name));

        _clock.Now += TimeSpan.FromSeconds(5);
        await _shell.OnSampledAsync(isWindowActive: true);
        Assert.Equal(readings, _activity.Readings);
        Assert.Null(Notifier.Current);

        _probe.Answers = true;
        _clock.Now += TimeSpan.FromMinutes(1);
        await Connection.OnSampledAsync();
        Assert.True(_shell.IsResponding);
        Assert.Equal(readings + 1, _activity.Readings);
    }

    [Fact]
    public async Task A_failed_reading_does_not_empty_the_page()
    {
        await OpenAsync();
        _activity.Failure = new WslException("broken");
        await ((IAsyncRelayCommand)_page.HeaderActions[0].Command).ExecuteAsync(null);
        Assert.NotEmpty(_page.Rows);
        Assert.Equal(NotificationKind.Error, Notifier.Current?.Kind);
    }

    [Fact]
    public async Task Restarting_a_silent_wsl_forces_it()
    {
        await OpenAsync();
        await GoSilentAsync();
        await _shell.RestartWslCommand.ExecuteAsync(null);
        Assert.Equal(["force shutdown", "start Ubuntu"], _gateway.Calls.Where(c => c != "running"));
        Assert.Equal(Strings.ForceRestartMessage, _dialogs.LastMessage);
        Assert.Equal(Strings.WslSilentAfterRestart.With(Connection.SilentSince!.Value.LocalDateTime), _shell.SilenceDetail);
    }

    [Fact]
    public async Task Pages_are_read_ahead_one_at_a_time_and_not_again_too_soon()
    {
        _vm.Current = _vm.Current with { Cores = 0.2 };
        await _shell.InitializeAsync();
        await _shell.OnSampledAsync(isWindowActive: false);
        Assert.Equal(0, _activity.Readings);

        for (var i = 0; i < 10; i++) await SampleAsync();
        Assert.Equal(1, _activity.Readings);

        _shell.CurrentPage = _page;
        Assert.NotEmpty(_page.Rows);
        Assert.Equal($"{Strings.Programs} (2)", _page.Tabs[0].Label);
    }

    [Fact]
    public async Task Nothing_is_read_ahead_while_wsl_is_busy_or_the_distribution_is_off()
    {
        _vm.Current = _vm.Current with { Cores = 3 };
        await _shell.InitializeAsync();
        await SampleAsync();
        _vm.Current = _vm.Current with { Cores = 0 };
        _gateway.Running.Clear();
        await SampleAsync();
        Assert.Equal(0, _activity.Readings);
    }

    [Fact]
    public async Task Order_of_the_columns_is_kept_for_each_table()
    {
        await OpenAsync();
        _page.Table!.MoveBy(_page.Table.Headers[3], -1);
        Assert.Equal([0, 1, 3, 2], _settings.Current.Tables["ActivityViewModel.Programs"].Columns);
        Assert.Equal(["400 MB", "app", "50%"], _page.Rows[0].Columns.Skip(1).Select(c => ((Presentation.Tables.TableCell)c).Text));
    }

    private async Task OpenAsync()
    {
        await _shell.InitializeAsync();
        _shell.CurrentPage = _page;
    }

    private Task SampleAsync()
    {
        _clock.Now += VmWatcher.Interval;
        _services.GetRequiredService<VmWatcher>().Tick();
        return _shell.OnSampledAsync(isWindowActive: true);
    }

    private Task GoSilentAsync()
    {
        _probe.Answers = false;
        return Connection.CheckAsync("Ubuntu", _clock.Now);
    }

    private sealed class FourProcessors : IVmConfiguration
    {
        public VmLimits ReadLimits() => new(null, 4);
        public VmOptions ReadOptions() => WslConfigText.ReadOptions("");
        public void Apply(VmProfile profile) { }
        public void Apply(VmOptions options) { }
    }
}
