using Distrodeck.Application.Snapshots;
using Distrodeck.Domain.Snapshots;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Snapshots;

public sealed class SnapshotSetup(SnapshotService snapshots, DistributionSession session, IDialogService dialogs, Notifier notifier)
{
    private const int MinimumPasswordLength = 8;

    private readonly FrequencyChoices _frequencies = new(1, 3, 7);

    public async Task<bool> RunAsync()
    {
        if (session.SelectableNames.Count == 0)
        {
            notifier.Show(Strings.NoDistributions, NotificationKind.Error);
            return false;
        }

        if (AskOptions() is not { } options || !session.Request(options.Distribution)) return false;
        return await notifier.RunOperationAsync(
            () => snapshots.ConnectAsync(options.Distribution, new SnapshotAccess(options.Folder, options.Password), options.EveryDays, options.IsEnabled),
            Strings.Connecting.With(options.Folder), Strings.SnapshotsReady);
    }

    private SetupOptions? AskOptions()
    {
        var plan = snapshots.Plan;
        var password = snapshots.Password.Length > 0 ? snapshots.Password : SnapshotService.CreatePassword();
        var result = dialogs.ShowForm(new(Strings.ConfigureSnapshots, Strings.Save,
        [
            new(Strings.SnapshotFolder, plan.Folder) { Browse = () => dialogs.PickFolder(Strings.SnapshotFolder) },
            new(Strings.Distribution, session.SelectedName ?? session.SelectableNames[0], session.SelectableNames),
            new(Strings.Frequency, _frequencies.LabelOf(plan.EveryDays), _frequencies.Labels),
            new(Strings.SnapshotPassword, password),
        ])
        {
            Message = Strings.SnapshotPasswordMessage,
            Toggle = (Strings.SnapshotAutomatically, plan.IsEnabled || !snapshots.IsConfigured),
            Validate = Check,
        });
        return result is null ? null : new(result.Values[0], result.Values[1], _frequencies.DaysOf(result.Values[2]), result.Values[3], result.Toggle);
    }

    private static string? Check(FormResult result)
    {
        if (result.Values[0].Length == 0) return Strings.FolderRequired;
        return result.Values[3].Length < MinimumPasswordLength ? Strings.SnapshotShortPassword.With(MinimumPasswordLength) : null;
    }

    private sealed record SetupOptions(string Folder, string Distribution, int EveryDays, string Password, bool IsEnabled);
}
