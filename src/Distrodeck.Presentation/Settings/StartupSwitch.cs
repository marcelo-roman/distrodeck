using Distrodeck.Application.Desktop;
using Distrodeck.Application.Settings;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Settings;

public sealed class StartupSwitch(IStartupRegistration startup, IDesktop desktop, IDialogService dialogs)
{
    private const string StartupSettings = "ms-settings:startupapps";

    public bool IsOn => startup.IsEnabled;

    // Windows has the last word on a package: what was turned off in Task Manager can only be turned on there.
    public bool TrySet(bool isOn)
    {
        startup.IsEnabled = isOn;
        if (startup.IsEnabled == isOn) return true;
        if (dialogs.Confirm(Strings.StartupBlockedTitle, Strings.StartupBlockedMessage, Strings.OpenWindowsSettings)) desktop.OpenUrl(StartupSettings);
        return false;
    }
}
