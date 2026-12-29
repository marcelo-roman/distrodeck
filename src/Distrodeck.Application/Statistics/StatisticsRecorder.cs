using System.Security.Cryptography;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Audit;

namespace Distrodeck.Application.Statistics;

// Counts what is used, only for who agreed to it. It takes nothing but names that are written in this source code:
// no text typed by the user, no name, path, command or message ever gets here. docs/privacy.md lists all of it.
public sealed class StatisticsRecorder : IBackgroundJob
{
    public const int LargestBatch = 25;
    private const int LongestQueue = 200;

    private static readonly TimeSpan SendInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan LongestPause = TimeSpan.FromHours(1);
    private static readonly TimeSpan OldestEvent = TimeSpan.FromHours(20); // the service refuses what is older than a day

    private readonly IStatisticsSender _sender;
    private readonly ISettingsStore _settings;
    private readonly TimeProvider _clock;
    private readonly Lock _lock = new();
    private readonly List<StatisticsEvent> _waiting = [];
    private string _session = "";
    private DateTimeOffset _lastEventAt;
    private DateTimeOffset _nextSendAt;
    private bool _isOpeningCounted;

    public StatisticsRecorder(IStatisticsSender sender, ISettingsStore settings, AuditTrail audit, WslConnection connection, TimeProvider clock)
    {
        (_sender, _settings, _clock) = (sender, settings, clock);
        audit.Recorded += (_, entry) => CountAction(entry);
        connection.Changed += (_, _) =>
        {
            if (!connection.IsResponding) Count("wsl_not_responding");
        };
    }

    public bool IsAvailable => _sender.IsAvailable;
    public bool NeedsAnswer => IsAvailable && _settings.Current.SharesStatistics is null;
    public bool IsOn => IsAvailable && _settings.Current.SharesStatistics == true;

    public void Answer(bool isAccepted)
    {
        _settings.Current.SharesStatistics = isAccepted;
        _settings.Save();
        if (isAccepted) CountOpening();
        else lock (_lock) _waiting.Clear();
    }

    public void CountPage(string page) => Count("page_opened", ("page", page));

    // Only the kind of the error. Its message may have a path or a name.
    public void CountError(Exception error) => Count("error", ("type", error.GetType().Name));

    public async Task OnSampledAsync()
    {
        CountOpening();
        var now = _clock.GetUtcNow();
        if (!IsOn || now < _nextSendAt || Take(now) is not { Count: > 0 } events) return;
        _nextSendAt = now + SendInterval;
        if (!await _sender.SendAsync(events)) PutBack(events);
    }

    private void CountOpening()
    {
        if (_isOpeningCounted || !IsOn) return;
        _isOpeningCounted = true;
        Count("app_opened");
    }

    private void CountAction(AuditEntry entry)
    {
        if (entry.Origin == AuditOrigin.User) Count("action", ("action", $"{entry.Action}"), ("outcome", $"{entry.Outcome}"));
    }

    private void Count(string name, params (string Key, string Value)[] details)
    {
        if (!IsOn) return;
        var now = _clock.GetUtcNow();
        lock (_lock)
        {
            if (_waiting.Count >= LongestQueue) return;
            if (now - _lastEventAt > LongestPause) _session = StartSession(now);
            _lastEventAt = now;
            _waiting.Add(new(now, _session, name, details.ToDictionary(d => d.Key, d => d.Value)));
        }
    }

    private List<StatisticsEvent> Take(DateTimeOffset now)
    {
        lock (_lock)
        {
            _waiting.RemoveAll(e => now - e.At > OldestEvent);
            var events = _waiting.Take(LargestBatch).ToList();
            _waiting.RemoveRange(0, events.Count);
            return events;
        }
    }

    private void PutBack(IReadOnlyList<StatisticsEvent> events)
    {
        lock (_lock)
        {
            if (IsOn) _waiting.InsertRange(0, events);
        }
    }

    // It lives in memory and changes at each opening, so it does not follow anyone.
    private static string StartSession(DateTimeOffset now) => $"{now.ToUnixTimeSeconds()}{RandomNumberGenerator.GetInt32(100_000_000):00000000}";
}
