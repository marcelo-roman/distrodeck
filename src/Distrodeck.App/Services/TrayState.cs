using Distrodeck.Application.VirtualMachine;

namespace Distrodeck.App.Services;

internal enum TrayState { Off, On, Busy, Silent }

internal static class TrayStates
{
    public static TrayState Of(VmWatcher watcher, WslConnection connection)
    {
        if (!connection.IsResponding) return TrayState.Silent;
        if (!watcher.Current.IsRunning) return TrayState.Off;
        return watcher.IsBusy ? TrayState.Busy : TrayState.On;
    }
}
