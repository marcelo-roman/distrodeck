using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Maintenance;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Statistics;

namespace Distrodeck.Presentation.Home;

public sealed partial class HomeViewModel(
    VmWatcher watcher, DistributionMonitor monitor, UsageRecorder usage, DistributionSession session, CommandService commands, CommandRunner runner, ContainerListViewModel containers,
    IVmConfiguration configuration, IDiskSpace diskSpace, IDesktop desktop, StatisticsViewModel statistics, Notifier notifier) : PageViewModel
{
    private const double UnlimitedChartMargin = 1.2;
    private const string NotMeasured = "—";

    private bool _isMeasuring;

    public override string Title => Strings.Home;
    public override string Glyph => Glyphs.Home;
    public ContainerListViewModel Containers { get; } = containers;
    public StatisticsViewModel Statistics { get; } = statistics;

    [ObservableProperty] public partial bool IsOn { get; private set; }
    [ObservableProperty] public partial bool IsWslOn { get; private set; }
    [ObservableProperty] public partial Logo Logo { get; private set; }
    [ObservableProperty] public partial string? LogoImage { get; private set; }
    [ObservableProperty] public partial string State { get; private set; } = "";
    [ObservableProperty] public partial string StateDetail { get; private set; } = "";
    [ObservableProperty] public partial string TerminalLabel { get; private set; } = "";
    [ObservableProperty] public partial string? ForgottenMessage { get; private set; }
    [ObservableProperty] public partial string Memory { get; private set; } = "";
    [ObservableProperty] public partial string MemoryDetail { get; private set; } = "";
    [ObservableProperty] public partial ChartSeries? MemoryChart { get; private set; }
    [ObservableProperty] public partial string Cpu { get; private set; } = "";
    [ObservableProperty] public partial string CpuDetail { get; private set; } = "";
    [ObservableProperty] public partial ChartSeries? CpuChart { get; private set; }
    [ObservableProperty] public partial string Disk { get; private set; } = "";
    [ObservableProperty] public partial string DiskDetail { get; private set; } = "";
    [ObservableProperty] public partial string DiskFree { get; private set; } = "";
    [ObservableProperty] public partial double DiskUsage { get; private set; }
    [ObservableProperty] public partial UsageWeekViewModel? Week { get; private set; }
    [ObservableProperty] public partial IReadOnlyList<ActionViewModel> Shortcuts { get; private set; } = [];

    public override void Refresh()
    {
        Shortcuts = [.. commands.Commands.Where(c => c.IsFavorite).Select(c => new ActionViewModel(c.Name, Glyphs.Play, new AsyncRelayCommand(() => runner.RunAsync(c))))];
        ShowMeasurements();
        ShowWeek();
        _ = MeasureAsync();
        _ = Containers.RefreshAsync();
    }

    public override void OnSampled(bool isWindowActive)
    {
        ShowMeasurements();
        if (!isWindowActive) return;
        ShowWeek();
        // Measuring and listing containers enter the distribution and delay its shutdown, so they only happen while the user is looking.
        _ = MeasureAsync();
        _ = Containers.RefreshIfOldAsync();
    }

    private async Task MeasureAsync()
    {
        if (_isMeasuring || !IsOn || !session.IsResponding || session.SelectedName is not { } name) return;
        _isMeasuring = true;
        try
        {
            await monitor.MeasureAsync(name);
        }
        catch (WslException)
        {
        }

        _isMeasuring = false;
        ShowMeasurements();
        if (name != session.SelectedName) await MeasureAsync();
    }

    private void ShowMeasurements()
    {
        ShowState(watcher.Current);
        var limits = configuration.ReadLimits();
        var history = IsOn ? monitor.HistoryOf(session.SelectedName!) : [];
        ShowMemory(watcher.Current, history, limits);
        ShowCpu(watcher.Current, history, limits);
        ShowDisk();
    }

    private void ShowState(VmSample vm)
    {
        (IsWslOn, IsOn) = (vm.IsRunning, session.SelectedName is { } name && session.IsRunning(name));
        State = session.SelectedName ?? (vm.IsRunning ? Strings.WslOn : Strings.WslOff);
        StateDetail = vm.IsRunning ? DescribeWsl(vm) : Strings.WslOffDetail;
        (Logo, LogoImage) = (DistributionLogos.Of(session.Selected), session.Selected?.IconPath);
        TerminalLabel = IsOn ? Strings.OpenTerminal : Strings.StartAndOpenTerminal;
        ForgottenMessage = watcher.IsForgotten ? Strings.ForgottenMessage.With(watcher.IdleFor!.Value.ToShortText(), vm.MemoryBytes.ToGigabytes()) : null;
    }

    private string DescribeWsl(VmSample vm) =>
        $"{(IsOn ? Strings.Running : Strings.Stopped)} · {Strings.WslOnDetail.With(vm.StartedAt, session.All.Count(d => d.IsRunning), session.All.Count)}";

    private void ShowMemory(VmSample vm, IReadOnlyList<DistributionLoad> history, VmLimits limits)
    {
        var maximum = limits.MemoryBytes ?? Math.Max(1, history.Select(s => s.MemoryBytes).DefaultIfEmpty().Max() * UnlimitedChartMargin);
        Memory = history.Count > 0 ? history[^1].MemoryBytes.ToGigabytes() : NotMeasured;
        MemoryDetail = $"{Strings.WholeWsl.With(vm.MemoryBytes.ToGigabytes())} · {(limits.MemoryBytes is { } limit ? Strings.MemoryLimit.With(limit.ToGigabytes()) : Strings.NoLimit)}";
        if (vm.ContainerMemoryBytes > 0) MemoryDetail += $" · {Strings.WslContainersMemory.With(vm.ContainerMemoryBytes.ToGigabytes())}";
        MemoryChart = new([.. history.Select(s => (double)s.MemoryBytes)], maximum, VmWatcher.HistoryLength);
    }

    private void ShowCpu(VmSample vm, IReadOnlyList<DistributionLoad> history, VmLimits limits)
    {
        var processors = limits.Processors ?? Environment.ProcessorCount;
        Cpu = history.Count > 0 ? Percentage(history[^1].Cores) : NotMeasured;
        CpuDetail = $"{Strings.WholeWsl.With(Percentage(vm.Cores))} · {Strings.CpuDetail.With(processors)}";
        CpuChart = new([.. history.Select(s => s.Cores)], processors, VmWatcher.HistoryLength);

        string Percentage(double cores) => $"{Math.Min(100, cores / processors * 100):0}%";
    }

    private void ShowDisk()
    {
        Disk = (session.Selected?.DiskBytes ?? 0).ToGigabytes();
        DiskDetail = Strings.DiskDetail.With(session.All.Sum(d => d.DiskBytes).ToGigabytes());
        if (session.Selected is not { DiskBytes: > 0 } selected) return;
        var volume = diskSpace.GetVolume(selected.DiskPath);
        DiskUsage = volume.UsedFraction;
        DiskFree = Strings.DiskFree.With(volume.FreeBytes.ToGigabytes(), selected.DiskPath[..2]);
    }

    private void ShowWeek()
    {
        var week = UsageWeekViewModel.From(usage);
        if (Week is null || !Week.LooksLike(week)) Week = week;
    }

    [RelayCommand]
    private async Task OpenTerminal()
    {
        if (session.SelectedName is { } name) await notifier.RunAsync(() => desktop.OpenTerminal(name));
    }

    [RelayCommand]
    private Task Restart() => session.Selected is { } selected ? session.RestartAsync(selected) : Task.CompletedTask;

    [RelayCommand]
    private Task Shutdown() => session.ShutdownWslAsync();
}
