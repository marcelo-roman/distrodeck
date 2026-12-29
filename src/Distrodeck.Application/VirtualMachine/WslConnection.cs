using Distrodeck.Application.Errors;

namespace Distrodeck.Application.VirtualMachine;

// Knows whether WSL answers, so that the rest of the app never waits for it. A command without an answer is only a suspicion:
// a short check confirms it. While WSL is silent no other command starts, except the checks, at growing intervals, and what can bring it back.
public sealed class WslConnection(IWslProbe probe, TimeProvider clock) : IBackgroundJob
{
    private static readonly TimeSpan FirstInterval = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan LongestInterval = TimeSpan.FromMinutes(1);

    private readonly Lock _lock = new();
    private Task? _check;
    private TimeSpan _interval = FirstInterval;
    private DateTimeOffset _nextCheckAt;
    private int _operations;

    public event EventHandler? Changed;

    public DateTimeOffset? SilentSince { get; private set; }
    public bool IsResponding => SilentSince is null;

    public Task OnSampledAsync() => IsResponding || clock.GetUtcNow() < _nextCheckAt ? Task.CompletedTask : CheckAsync();

    public async Task EnsureRespondingAsync()
    {
        if (_check is { } running) await running;
        if (SilentSince is { } since) throw new WslNotRespondingException(since);
    }

    public Task CheckAsync() => CheckAsync(null, SilentSince ?? clock.GetUtcNow());

    public Task CheckAsync(string? distribution, DateTimeOffset askedAt)
    {
        lock (_lock)
        {
            if (_check is not { IsCompleted: false }) _check = AskAsync(distribution, askedAt);
            return _check;
        }
    }

    // WSL may keep every other command waiting while it copies, moves or stops a distribution. That is not a failure.
    public IDisposable Occupy()
    {
        Interlocked.Increment(ref _operations);
        return new Operation(this);
    }

    private async Task AskAsync(string? distribution, DateTimeOffset askedAt)
    {
        var answers = await probe.AnswersAsync(distribution);
        if (!answers && _operations > 0 && IsResponding) return;
        _interval = answers || IsResponding ? FirstInterval : Longer(_interval);
        _nextCheckAt = clock.GetUtcNow() + _interval;
        if (answers == IsResponding) return;
        SilentSince = answers ? null : askedAt;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static TimeSpan Longer(TimeSpan interval) => interval * 2 < LongestInterval ? interval * 2 : LongestInterval;

    private sealed class Operation(WslConnection connection) : IDisposable
    {
        private bool _hasEnded;

        public void Dispose()
        {
            if (_hasEnded) return;
            _hasEnded = true;
            Interlocked.Decrement(ref connection._operations);
        }
    }
}
