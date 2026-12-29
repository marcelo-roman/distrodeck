using System.Windows.Forms;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Terminals;
using Distrodeck.Presentation.VirtualMachine;

namespace Distrodeck.App.Services;

internal sealed class TrayMenu(
    VmWatcher watcher, WslConnection connection, DistributionSession session, IDistributionGateway distributions, IDesktop desktop, IDialogService dialogs, Notifier notifier,
    WindowManager windows, ProfileService profiles, ProfileSwitcher switcher, TerminalPanelViewModel terminal)
{
    public ContextMenuStrip Create()
    {
        var menu = new ContextMenuStrip();
        menu.Opening += (_, e) =>
        {
            Fill(menu.Items);
            e.Cancel = false;
        };
        return menu;
    }

    private void Fill(ToolStripItemCollection items)
    {
        items.Clear();
        items.Add(Strings.OpenPanel, null, (_, _) => windows.Show());
        items.Add(BuildTerminalMenu());
        items.Add(BuildProfileMenu());
        items.Add(new ToolStripMenuItem(Strings.RestartWithEllipsis, null, async (_, _) => await session.RestartWslAsync()) { Enabled = watcher.Current.IsRunning || !connection.IsResponding });
        items.Add(new ToolStripMenuItem(Strings.ShutdownWithEllipsis, null, async (_, _) => await session.ShutdownWslAsync()) { Enabled = watcher.Current.IsRunning || !connection.IsResponding });
        items.Add(new ToolStripSeparator());
        items.Add(Strings.Exit, null, (_, _) => Exit());
    }

    private ToolStripMenuItem BuildTerminalMenu()
    {
        var menu = new ToolStripMenuItem(Strings.OpenTerminal);
        foreach (var distribution in distributions.ReadRegistered().Where(d => d.CanModify))
            menu.DropDownItems.Add(distribution.Name, null, (_, _) => desktop.OpenTerminal(distribution.Name));
        menu.Enabled = menu.DropDownItems.Count > 0;
        return menu;
    }

    private ToolStripMenuItem BuildProfileMenu()
    {
        var menu = new ToolStripMenuItem(Strings.Profiles);
        foreach (var profile in profiles.Profiles)
            menu.DropDownItems.Add(new ToolStripMenuItem(profile.Name, null, async (_, _) => await switcher.ApplyAsync(profile)) { Checked = profiles.IsCurrent(profile) });
        return menu;
    }

    private void Exit()
    {
        var warning = terminal.HasJobs ? Strings.CloseWithJobs : Strings.CloseWithOperation;
        if ((notifier.IsBusy || terminal.HasJobs) && !dialogs.Confirm(Strings.Exit, warning, Strings.Exit)) return;
        System.Windows.Application.Current.Shutdown();
    }
}
