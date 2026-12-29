using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.VirtualMachine;

public sealed class UsageRecorder : IBackgroundJob
{
    private const int DaysKept = 90;
    private static readonly TimeSpan IdleAfter = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan SaveInterval = TimeSpan.FromMinutes(5);

    private static readonly TimeSpan LongestGap = VmWatcher.Interval * 3;

    private readonly VmWatcher _watcher;
    private readonly IUsageStore _store;
    private readonly TimeProvider _clock;
    private readonly List<DailyUsage> _days;
    private DateTime? _previousAt;
    private DateTime _savedAt;

    public UsageRecorder(VmWatcher watcher, IUsageStore store, TimeProvider clock)
    {
        (_watcher, _store, _clock) = (watcher, store, clock);
        _days = [.. store.Load()];
        _savedAt = Now;
    }

    private DateTime Now => _clock.GetLocalNow().DateTime;

    public IReadOnlyList<DailyUsage> GetLastDays(int count)
    {
        var today = DateOnly.FromDateTime(Now);
        return [.. Enumerable.Range(0, count).Select(i => today.AddDays(i - count + 1)).Select(day => _days.Find(d => d.Day == day) ?? new(day))];
    }

    public Task OnSampledAsync()
    {
        Record();
        return Task.CompletedTask;
    }

    public void Save()
    {
        _savedAt = Now;
        _store.Save(_days);
    }

    private void Record()
    {
        var (now, elapsed) = (Now, Now - _previousAt);
        _previousAt = now;
        if (!_watcher.Current.IsRunning || elapsed is not { } time || time > LongestGap || time < TimeSpan.Zero) return;

        var today = DateOnly.FromDateTime(now);
        var index = _days.FindIndex(d => d.Day == today);
        if (index < 0)
        {
            _days.RemoveAll(d => d.Day < today.AddDays(-DaysKept));
            _days.Add(new(today));
            index = _days.Count - 1;
        }

        _days[index] = _days[index].Add(time, _watcher.IdleFor >= IdleAfter, _watcher.Current.MemoryBytes / (double)(1L << 30));
        if (now - _savedAt >= SaveInterval) Save();
    }
}
