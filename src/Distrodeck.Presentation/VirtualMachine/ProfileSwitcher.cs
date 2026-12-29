using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.VirtualMachine;

public sealed class ProfileSwitcher(ProfileService profiles, VmWatcher watcher, DistributionSession session, IDialogService dialogs, Notifier notifier)
{
    public async Task ApplyAsync(VmProfile profile)
    {
        if (await notifier.RunAsync(() => profiles.Apply(profile), Strings.ProfileApplied.With(profile.Name))) await OfferRestartAsync();
    }

    public async Task ApplyAsync(VmOptions options)
    {
        if (await notifier.RunAsync(() => profiles.Apply(options), Strings.OptionsApplied)) await OfferRestartAsync();
    }

    private async Task OfferRestartAsync()
    {
        if (watcher.Current.IsRunning && dialogs.Confirm(Strings.ProfileRestartTitle, Strings.ProfileRestartMessage, Strings.ShutdownNow))
            await session.ShutdownWslAsync(isConfirmed: true);
    }
}
