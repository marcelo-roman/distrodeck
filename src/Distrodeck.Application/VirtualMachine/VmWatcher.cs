using Distrodeck.Application.Settings;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.VirtualMachine;

public sealed class VmWatcher(IVmMonitor monitor, IVmConfiguration configuration, ISettingsStore settings, TimeProvider clock)
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);
    public const int HistoryLength = 120;
    public static readonly TimeSpan HistorySpan = Interval * HistoryLength;
    private static readonly TimeSpan BusyRepeatInterval = TimeSpan.FromHours(1);

    private readonly IdleDetector _idleDetector = new(repeatInterval: TimeSpan.FromHours(2));
    private readonly List<VmSample> _history = [];
    private DateTime? _busyNotifiedAt;
    private int _processors = Environment.ProcessorCount;

    public event EventHandler? Sampled;
    public event EventHandler? IdleDetected;

    public event EventHandler? BusyDetected;

    public VmSample Current { get; private set; } = VmSample.Off;
    public IReadOnlyList<VmSample> History => _history;
    public TimeSpan? IdleFor => _idleDetector.IdleFor(Now);
    public double AverageCores => _history.Count == 0 ? 0 : _history.Average(s => s.Cores);
    public double AveragePercent => ToPercent(AverageCores);
    public bool IsBusy => Current.IsRunning && ToPercent(Current.Cores) >= settings.Current.BusyPercent;
    public bool IsForgotten => IdleFor >= IdleLimit;

    private DateTime Now => clock.GetLocalNow().DateTime;
    private TimeSpan IdleLimit => TimeSpan.FromMinutes(settings.Current.IdleMinutes);

    public void Tick()
    {
        Current = monitor.Sample();
        _processors = Math.Max(1, configuration.ReadLimits().Processors ?? Environment.ProcessorCount);
        _history.Add(Current);
        if (_history.Count > HistoryLength) _history.RemoveAt(0);

        var shouldNotify = _idleDetector.Observe(Now, Current, IdleLimit);
        Sampled?.Invoke(this, EventArgs.Empty);
        if (shouldNotify && settings.Current.NotifyWhenIdle) IdleDetected?.Invoke(this, EventArgs.Empty);
        ObserveLoad();
    }

    private void ObserveLoad()
    {
        if (_history.Count < HistoryLength || AveragePercent < settings.Current.BusyPercent || Now - _busyNotifiedAt < BusyRepeatInterval) return;
        _busyNotifiedAt = Now;
        if (settings.Current.NotifyWhenBusy) BusyDetected?.Invoke(this, EventArgs.Empty);
    }

    // Of all the processors that WSL may use.
    public double ToPercent(double cores) => cores / _processors * 100;
}
