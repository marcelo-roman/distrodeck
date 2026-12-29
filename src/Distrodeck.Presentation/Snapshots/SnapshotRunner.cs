using Distrodeck.Application.Snapshots;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Snapshots;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Snapshots;

public sealed class SnapshotRunner : IBackgroundJob
{
    private static readonly TimeSpan RetryInterval = TimeSpan.FromHours(3);
    private static readonly TimeSpan LookupInterval = TimeSpan.FromMinutes(5);

    private readonly SnapshotService _snapshots;
    private readonly DistributionSession _session;
    private readonly VmWatcher _watcher;
    private readonly Notifier _notifier;
    private readonly TimeProvider _clock;
    private DateTimeOffset _nextCheckAt;
    private bool _isStopping;

    public SnapshotRunner(SnapshotService snapshots, DistributionSession session, VmWatcher watcher, Notifier notifier, TimeProvider clock) =>
        (_snapshots, _session, _watcher, _notifier, _clock) = (snapshots, session, watcher, notifier, clock);

    public event EventHandler<string>? Announced;
    public event EventHandler? Progressed;

    public event EventHandler? Finished;

    public bool IsRunning { get; private set; }

    public SnapshotProgress? Progress { get; private set; }

    public Task OnSampledAsync() => CheckAsync();

    public async Task RunAsync(bool isAutomatic = false)
    {
        if (IsRunning) return;
        Begin();
        try
        {
            var result = await CopyAsync();
            if (!isAutomatic) _notifier.Show(Describe(result));
        }
        catch (Exception) when (_isStopping)
        {
            _notifier.Show(Strings.SnapshotStopped);
        }
        catch (Exception e) when (ErrorDescriber.IsExpected(e))
        {
            HandleFailure(e);
        }
        finally
        {
            End();
        }
    }

    private void Begin()
    {
        (IsRunning, _isStopping) = (true, false);
        _nextCheckAt = _clock.GetUtcNow() + RetryInterval;
        ShowProgress(null);
    }

    private async Task<SnapshotResult> CopyAsync()
    {
        var result = await _snapshots.CreateAsync(new Progress<SnapshotProgress>(Report));
        ShowProgress(null);
        await _snapshots.MaintainIfDueAsync();
        return result;
    }

    private void HandleFailure(Exception error)
    {
        _watcher.Tick();
        if (!_watcher.Current.IsRunning)
        {
            _nextCheckAt = default;
            return;
        }

        var text = ErrorDescriber.Describe(error);
        _notifier.Show(text, NotificationKind.Error);
        Announced?.Invoke(this, Strings.SnapshotFailed.With(text));
    }

    private void End()
    {
        (IsRunning, Progress) = (false, null);
        Finished?.Invoke(this, EventArgs.Empty);
    }

    public async Task StopAsync()
    {
        if (!IsRunning) return;
        _isStopping = true;
        await _notifier.RunAsync(_snapshots.StopAsync, Strings.SnapshotStopping);
    }

    private static string Describe(SnapshotResult result)
    {
        var text = Strings.SnapshotDone.With(result.AddedBytes.ToSize());
        if (result.SkippedContainers.Count > 0) text += " " + Strings.SnapshotSkipped.With(string.Join(", ", result.SkippedContainers));
        return result.HasUnreadFiles ? text + " " + Strings.SnapshotUnread : text;
    }

    private void Report(SnapshotProgress progress)
    {
        if (IsRunning) ShowProgress(progress);
    }

    private void ShowProgress(SnapshotProgress? progress)
    {
        Progress = progress;
        Progressed?.Invoke(this, EventArgs.Empty);
    }

    private async Task CheckAsync()
    {
        var now = _clock.GetUtcNow();
        if (IsRunning || now < _nextCheckAt || !_watcher.Current.IsRunning || !_session.IsResponding || !_snapshots.IsDue) return;
        _nextCheckAt = now + LookupInterval;
        await _session.RefreshAsync();
        if (_session.IsRunning(_snapshots.Plan.Distribution)) await RunAsync(isAutomatic: true);
    }
}
