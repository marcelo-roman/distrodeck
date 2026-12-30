using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;

namespace Distrodeck.Application.Audit;

public sealed class AuditTrail
{
    private const int LongestDetail = 500;
    private static readonly TimeSpan NormalShutdown = TimeSpan.FromSeconds(30);

    private readonly IAuditStore _store;
    private readonly ISettingsStore _settings;
    private readonly TimeProvider _clock;
    private readonly Lock _lock = new();
    private readonly List<AuditEntry> _entries;
    private readonly AsyncLocal<bool> _isAutomatic = new();
    private readonly AsyncLocal<bool> _isTracking = new();
    private DateTimeOffset _shutdownExpectedUntil;

    public AuditTrail(IAuditStore store, ISettingsStore settings, TimeProvider clock)
    {
        (_store, _settings, _clock) = (store, settings, clock);
        _entries = [.. store.Load()];
        Prune();
    }

    public event EventHandler? Changed;

    public event EventHandler<AuditEntry>? Recorded;

    public IReadOnlyList<AuditEntry> Entries
    {
        get { lock (_lock) return [.. Enumerable.Reverse(_entries)]; }
    }

    public bool IsShutdownExpected => _clock.GetUtcNow() < _shutdownExpectedUntil;

    public void ExpectShutdown(TimeSpan? within = null) => _shutdownExpectedUntil = _clock.GetUtcNow() + (within ?? NormalShutdown);

    public IDisposable AsAutomatic()
    {
        var previous = _isAutomatic.Value;
        _isAutomatic.Value = true;
        return new Scope(() => _isAutomatic.Value = previous);
    }

    public Task TrackAsync(AuditAction action, string target, Func<Task> work, string detail = "") => TrackAsync(action, target, work, () => detail);

    // The detail is asked at the end, for work that only then knows what it changed.
    public async Task TrackAsync(AuditAction action, string target, Func<Task> work, Func<string> describe)
    {
        if (_isTracking.Value)
        {
            await work();
            return;
        }

        _isTracking.Value = true;
        var pending = Begin(action, target, describe);
        try
        {
            await work();
            pending.End(AuditOutcome.Succeeded);
        }
        catch (Exception e)
        {
            pending.End(AuditOutcome.Failed, e.Message);
            throw;
        }
    }

    public void Track(AuditAction action, string target, Action work, string detail = "")
    {
        var pending = Begin(action, target, detail);
        try
        {
            work();
            pending.End(AuditOutcome.Succeeded);
        }
        catch (Exception e)
        {
            pending.End(AuditOutcome.Failed, e.Message);
            throw;
        }
    }

    public PendingAudit Begin(AuditAction action, string target, string detail = "") => Begin(action, target, () => detail);

    private PendingAudit Begin(AuditAction action, string target, Func<string> describe)
    {
        var (startedAt, started, origin) = (_clock.GetLocalNow(), _clock.GetTimestamp(), _isAutomatic.Value ? AuditOrigin.Automatic : AuditOrigin.User);
        return new((outcome, error) =>
            Add(new(startedAt, action, target, outcome, origin, Math.Round(_clock.GetElapsedTime(started).TotalSeconds, 1), Shorten(describe()), Shorten(error))));
    }

    public void Observe(AuditAction action) => Add(new(_clock.GetLocalNow(), action, Origin: AuditOrigin.Observed));

    public void Clear()
    {
        lock (_lock)
        {
            _entries.Clear();
            _store.Replace(_entries);
        }

        Add(new(_clock.GetLocalNow(), AuditAction.HistoryCleared));
    }

    public void Prune()
    {
        lock (_lock)
        {
            var oldest = _clock.GetUtcNow().AddDays(-_settings.Current.AuditDays);
            if (_entries.RemoveAll(e => e.At < oldest) > 0) _store.Replace(_entries);
        }
    }

    private void Add(AuditEntry entry)
    {
        lock (_lock)
        {
            _entries.Add(entry);
            _store.Append(entry);
        }

        Recorded?.Invoke(this, entry);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static string Shorten(string text) => text.Length <= LongestDetail ? text : text[..LongestDetail] + "…";

    private sealed class Scope(Action end) : IDisposable
    {
        public void Dispose() => end();
    }
}
