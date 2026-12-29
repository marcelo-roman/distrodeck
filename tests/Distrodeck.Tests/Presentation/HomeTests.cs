using System.Runtime.Versioning;
using Distrodeck.Application;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Infrastructure;
using Distrodeck.Presentation;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Home;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Shell;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.Tests;

[SupportedOSPlatform("windows")]
public sealed class HomeTests : IDisposable
{
    private readonly FakeDistributionGateway _gateway = new(Fakes.Distribution("Ubuntu", isDefault: true, diskBytes: 3L << 30), Fakes.Distribution("Debian", diskBytes: 1L << 30));
    private readonly PresentationTests.FakeDialogs _dialogs = new();
    private readonly FakeActivity _activity = new();
    private readonly ServiceProvider _services;
    private readonly DistributionSession _session;
    private readonly HomeViewModel _home;

    public HomeTests()
    {
        _services = new ServiceCollection().AddApplication().AddInfrastructure().AddPresentation()
            .AddSingleton<IDialogService>(_dialogs)
            .AddSingleton<IAppHost, FakeAppHost>()
            .AddSingleton<IClipboard, PresentationTests.FakeClipboard>()
            .AddSingleton<IAuditStore, FakeAuditStore>()
            .AddSingleton<IDistributionGateway>(_gateway)
            .AddSingleton<IActivityGateway>(_activity)
            .AddSingleton<IContainerGateway, NoContainers>()
            .AddSingleton<IWorkspaceGateway, PresentationTests.EmptyWorkspaceGateway>()
            .AddSingleton<IVmMonitor, RunningVm>()
            .AddSingleton<IVmConfiguration, NoLimits>()
            .AddSingleton<Application.Maintenance.IDiskSpace>(new FakeDiskSpace(1L << 40))
            .AddSingleton<ISettingsStore, FakeSettingsStore>()
            .AddSingleton<IUsageStore, NoUsage>()
            .BuildServiceProvider();
        (_session, _home) = (_services.GetRequiredService<DistributionSession>(), _services.GetRequiredService<HomeViewModel>());
        _services.GetRequiredService<VmWatcher>().Tick();
    }

    public void Dispose() => _services.Dispose();

    [Fact]
    public async Task Measurements_are_of_the_selected_distribution()
    {
        await OpenAsync("Ubuntu", "Debian");
        Assert.Equal(("Ubuntu", 2L.Gigabytes(), 3L.Gigabytes()), (_home.State, _home.Memory, _home.Disk));

        _session.SelectedName = "Debian";
        _home.Open();
        Assert.Equal(("Debian", 1L.Gigabytes(), 1L.Gigabytes()), (_home.State, _home.Memory, _home.Disk));
        Assert.Equal([1L << 30], _home.MemoryChart!.Values);
        Assert.Contains(8L.Gigabytes(), _home.MemoryDetail);
    }

    [Fact]
    public async Task A_distribution_that_is_off_is_not_measured()
    {
        await OpenAsync("Ubuntu");
        _activity.Measured.Clear();
        _session.SelectedName = "Debian";
        _home.Open();
        _home.OnSampled(isWindowActive: true);
        Assert.Empty(_activity.Measured);
        Assert.False(_home.IsOn);
        Assert.True(_home.IsWslOn);
        Assert.Empty(_home.MemoryChart!.Values);
    }

    [Fact]
    public async Task Nothing_is_measured_while_the_window_is_not_in_use()
    {
        await OpenAsync("Ubuntu");
        _activity.Measured.Clear();
        _home.OnSampled(isWindowActive: false);
        Assert.Empty(_activity.Measured);
    }

    [Fact]
    public async Task Restart_only_touches_the_selected_distribution()
    {
        await OpenAsync("Ubuntu", "Debian");
        _session.SelectedName = "Debian";
        await _home.RestartCommand.ExecuteAsync(null);
        Assert.Equal(["stop Debian", "start Debian"], _gateway.Calls.Where(c => c is not "running"));
    }

    [Fact]
    public async Task Shutdown_names_every_distribution_that_stops()
    {
        await OpenAsync("Ubuntu", "Debian");
        await _home.ShutdownCommand.ExecuteAsync(null);
        Assert.Contains(Strings.RunningNow.With("Ubuntu, Debian"), _dialogs.LastMessage);
    }

    [Fact]
    public async Task History_starts_again_after_an_interruption()
    {
        var clock = new FakeClock();
        var monitor = new DistributionMonitor(_activity, clock);
        await monitor.MeasureAsync("Ubuntu");
        clock.Now += VmWatcher.Interval;
        await monitor.MeasureAsync("Ubuntu");
        Assert.Equal(2, monitor.HistoryOf("Ubuntu").Count);
        Assert.Empty(monitor.HistoryOf("Debian"));

        clock.Now += TimeSpan.FromMinutes(5);
        Assert.Empty(monitor.HistoryOf("Ubuntu"));
        await monitor.MeasureAsync("Ubuntu");
        Assert.Single(monitor.HistoryOf("Ubuntu"));
    }

    private async Task OpenAsync(params string[] running)
    {
        _gateway.Running.UnionWith(running);
        await _session.RefreshAsync();
        _home.Open();
    }

    private sealed class FakeActivity : IActivityGateway
    {
        public List<string> Measured { get; } = [];

        public Task<DistributionLoad> MeasureAsync(string distribution)
        {
            Measured.Add(distribution);
            return Task.FromResult(new DistributionLoad(distribution == "Ubuntu" ? 2L << 30 : 1L << 30, 1));
        }

        public Task<ActivitySnapshot> ReadAsync(string distribution) => Task.FromResult(new ActivitySnapshot([], []));
        public Task<PortsSnapshot> ReadPortsAsync(string distribution) => Task.FromResult(new PortsSnapshot([], ""));
        public Task EndProcessAsync(string distribution, int id, string name) => Task.CompletedTask;
    }

    private sealed class NoContainers : IContainerGateway
    {
        public Task<IReadOnlyList<Container>> GetContainersAsync(string distribution) => Task.FromResult<IReadOnlyList<Container>>([]);
        public Task<IReadOnlyList<Container>> GetWslContainersAsync() => Task.FromResult<IReadOnlyList<Container>>([]);
        public Task StartAsync(string distribution, ContainerEngine engine, string container) => Task.CompletedTask;
        public Task StopAsync(string distribution, ContainerEngine engine, string container) => Task.CompletedTask;
    }

    private sealed class RunningVm : IVmMonitor
    {
        public VmSample Sample() => new(true, 1, 8L << 30, DateTime.Now);
    }

    private sealed class NoLimits : IVmConfiguration
    {
        public VmLimits ReadLimits() => VmLimits.Parse("");
        public VmOptions ReadOptions() => WslConfigText.ReadOptions("");
        public void Apply(VmProfile profile) { }
        public void Apply(VmOptions options) { }
    }

    private sealed class NoUsage : IUsageStore
    {
        public IReadOnlyList<DailyUsage> Load() => [];
        public void Save(IReadOnlyList<DailyUsage> days) { }
    }
}

file static class Sizes
{
    public static string Gigabytes(this long value) => (value << 30).ToGigabytes();
}
