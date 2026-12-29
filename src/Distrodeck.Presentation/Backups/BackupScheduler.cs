using Distrodeck.Application.Backups;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Backups;

public sealed class BackupScheduler : IBackgroundJob
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(6);
    private static readonly TimeSpan ReminderInterval = TimeSpan.FromDays(1);

    private readonly BackupService _backups;
    private readonly DistributionSession _session;
    private readonly VmWatcher _watcher;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;
    private DateTimeOffset _lastAttemptAt;
    private DateTimeOffset _remindedAt;

    public BackupScheduler(BackupService backups, DistributionSession session, VmWatcher watcher, Notifier notifier, TimeProvider clock)
    {
        (_backups, _session, _watcher, _notifier, _clock) = (backups, session, watcher, notifier, clock);
        _remindedAt = clock.GetUtcNow();
    }

    public event EventHandler<string>? Announced;

    public event EventHandler? Finished;

    public Task OnSampledAsync() => CheckAsync();

    public Task RunNowAsync() => RunAsync(_backups.Plan.Distributions, isAutomatic: false);

    private async Task RunAsync(IEnumerable<string> names, bool isAutomatic)
    {
        _lastAttemptAt = _clock.GetUtcNow();
        List<string> problems = [];
        foreach (var name in names.ToList())
        {
            await _session.RefreshAsync();
            if (isAutomatic && _session.IsRunning(name)) continue;
            if (await BackUpAsync(name) is { } problem) problems.Add(problem);
        }

        Announced?.Invoke(this, problems.Count == 0 ? Strings.BackupDone : string.Join(Environment.NewLine, problems));
        Finished?.Invoke(this, EventArgs.Empty);
    }

    private async Task<string?> BackUpAsync(string name)
    {
        if (_session.All.FirstOrDefault(d => d.Name == name) is not { } distribution)
        {
            _notifier.Show(Strings.BackupNoDistribution.With(name), NotificationKind.Error);
            return Strings.BackupNoDistribution.With(name);
        }

        var succeeded = await _notifier.RunOperationAsync(() => _backups.RunAsync(distribution), Strings.BackingUp.With(name), Strings.BackupDone);
        return succeeded ? null : $"{name}: {_notifier.Current?.Text ?? Strings.BackupFailed}";
    }

    private async Task CheckAsync()
    {
        if (_notifier.IsBusy || !_session.IsResponding || _backups.Due is not { Count: > 0 } due) return;
        var now = _clock.GetUtcNow();
        if (_watcher.Current.IsRunning)
        {
            Remind(now);
            return;
        }

        if (now - _lastAttemptAt >= RetryInterval) await RunAsync(due, isAutomatic: true);
    }

    private void Remind(DateTimeOffset now)
    {
        if (now - _remindedAt < ReminderInterval) return;
        _remindedAt = now;
        Announced?.Invoke(this, Strings.BackupWaiting);
    }
}
