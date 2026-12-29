using System.Diagnostics;

namespace Distrodeck.App.Services;

internal sealed class SingleInstance : IDisposable
{
    private const string Name = "Distrodeck";
    private const string ActivateName = $"{Name}.Activate";
    private const string ExitName = $"{Name}.Exit";

    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(15);

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _activate;
    private readonly EventWaitHandle _exit;
    private readonly RegisteredWaitHandle[] _registrations;

    private SingleInstance(Mutex mutex, EventWaitHandle activate)
    {
        (_mutex, _activate, _exit) = (mutex, activate, CreateSignal(ExitName));
        _registrations =
        [
            Listen(_activate, () => ActivationRequested?.Invoke(this, EventArgs.Empty)),
            Listen(_exit, () => ExitRequested?.Invoke(this, EventArgs.Empty)),
        ];
    }

    public event EventHandler? ActivationRequested;
    public event EventHandler? ExitRequested;

    public static SingleInstance? Claim()
    {
        var mutex = new Mutex(initiallyOwned: true, Name, out var isFirst);
        var activate = CreateSignal(ActivateName);
        if (isFirst) return new(mutex, activate);
        activate.Set();
        activate.Dispose();
        mutex.Dispose();
        return null;
    }

    // Returns when the other copy is gone and its files are free, or after a while: it stays if the person refuses to stop what it is doing.
    public static void EndOther()
    {
        if (!EventWaitHandle.TryOpenExisting(ExitName, out var exit)) return;
        using var current = Process.GetCurrentProcess();
        var others = Process.GetProcessesByName(current.ProcessName).Where(p => p.Id != current.Id && p.SessionId == current.SessionId).ToList();
        using (exit) exit.Set();
        var clock = Stopwatch.StartNew();
        foreach (var other in others)
        {
            using (other) other.WaitForExit(TimeSpan.FromTicks(Math.Max(0, (ExitTimeout - clock.Elapsed).Ticks)));
        }
    }

    public void Dispose()
    {
        foreach (var registration in _registrations) registration.Unregister(null);
        _activate.Dispose();
        _exit.Dispose();
        _mutex.Dispose();
    }

    private static EventWaitHandle CreateSignal(string name) => new(false, EventResetMode.AutoReset, name);

    private static RegisteredWaitHandle Listen(EventWaitHandle signal, Action action) =>
        ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => action(), null, Timeout.Infinite, executeOnlyOnce: false);
}
