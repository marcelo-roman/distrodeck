using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Product;
using Distrodeck.Application.Updates;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Tools;

namespace Distrodeck.Presentation.Updates;

public sealed class AppUpdate(
    UpdateChecker checker, IAppInstaller installer, IAppHost host, IDesktop desktop, IDialogService dialogs, ToolJobs jobs, AuditTrail audit, Notifier notifier)
{
    public AppRelease? Available => checker.Available;

    public bool InstallsItself => installer.CanInstall && Available is { SetupAddress: not null, SetupHash: not null };

    public async Task RunAsync()
    {
        if (Available is not { } release) return;
        if (!InstallsItself)
        {
            await notifier.RunAsync(() => desktop.OpenUrl(ProductInfo.LatestRelease));
            return;
        }

        if (jobs.IsBusy || notifier.IsBusy) notifier.Show(Strings.OperationInProgress, NotificationKind.Error);
        else if (dialogs.Confirm(Strings.UpdateTitle.With($"Distrodeck {release.Version}"), Strings.AppUpdateMessage, Strings.Update)) await InstallAsync(release);
    }

    private async Task InstallAsync(AppRelease release)
    {
        var setup = "";
        var isReady = await notifier.RunOperationAsync(async () => setup = await installer.DownloadAsync(release), Strings.Downloading.With($"Distrodeck {release.Version}"));
        if (!isReady) return;
        audit.Begin(AuditAction.AppUpdated, "Distrodeck", $"{UpdateChecker.CurrentVersion} → {release.Version}").End(AuditOutcome.Opened);
        if (await notifier.RunAsync(() => installer.Run(setup))) host.ExitForUpdate();
    }
}
