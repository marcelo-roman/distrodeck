using CommunityToolkit.Mvvm.ComponentModel;
using Distrodeck.Application.Errors;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Notifications;

public sealed partial class Notifier : ObservableObject
{
    private int _version;

    [ObservableProperty]
    public partial Notification? Current { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    public partial string? Operation { get; private set; }

    public bool IsBusy => Operation is not null;

    public void Show(string text, NotificationKind kind = NotificationKind.Success)
    {
        Current = new(text, kind);
        var version = ++_version;
        if (kind != NotificationKind.Progress) _ = HideLaterAsync(version, TimeSpan.FromSeconds(kind == NotificationKind.Error ? 10 : 4));
    }

    public async Task<bool> RunAsync(Func<Task> action, string? progress = null, string? done = null)
    {
        if (progress is not null) Show(progress, NotificationKind.Progress);
        try
        {
            await action();
            if (done is not null) Show(done);
            else if (Current?.Kind == NotificationKind.Progress) Current = null;
            return true;
        }
        catch (Exception e) when (ErrorDescriber.IsExpected(e))
        {
            Show(ErrorDescriber.Describe(e), NotificationKind.Error);
            return false;
        }
    }

    // For what the app reads by itself. The window already shows when WSL does not respond.
    public async Task<bool> ReadAsync(Func<Task> read, string? progress = null)
    {
        var hasRead = false;
        await RunAsync(async () =>
        {
            try
            {
                await read();
                hasRead = true;
            }
            catch (WslNotRespondingException)
            {
            }
        }, progress);
        return hasRead;
    }

    public Task<bool> RunAsync(Action action, string? done = null) => RunAsync(() => { action(); return Task.CompletedTask; }, done: done);

    public async Task<bool> RunOperationAsync(Func<Task> action, string description, string? done = null)
    {
        if (IsBusy)
        {
            Show(Strings.OperationInProgress, NotificationKind.Error);
            return false;
        }

        Operation = description;
        try
        {
            return await RunAsync(action, done: done);
        }
        finally
        {
            Operation = null;
        }
    }

    private async Task HideLaterAsync(int version, TimeSpan delay)
    {
        await Task.Delay(delay);
        if (version == _version) Current = null;
    }
}
