namespace Distrodeck.App.Services;

internal sealed class SingleInstance : IDisposable
{
    private const string Name = "Distrodeck";

    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly RegisteredWaitHandle _registration;

    private SingleInstance(Mutex mutex, EventWaitHandle signal)
    {
        (_mutex, _signal) = (mutex, signal);
        _registration = ThreadPool.RegisterWaitForSingleObject(signal, (_, _) => ActivationRequested?.Invoke(this, EventArgs.Empty), null, Timeout.Infinite, executeOnlyOnce: false);
    }

    public event EventHandler? ActivationRequested;

    public static SingleInstance? Claim()
    {
        var mutex = new Mutex(initiallyOwned: true, Name, out var isFirst);
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, $"{Name}.Activate");
        if (isFirst) return new(mutex, signal);
        signal.Set();
        signal.Dispose();
        mutex.Dispose();
        return null;
    }

    public void Dispose()
    {
        _registration.Unregister(null);
        _signal.Dispose();
        _mutex.Dispose();
    }
}
