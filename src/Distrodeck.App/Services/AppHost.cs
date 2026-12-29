using System.Diagnostics;
using System.Windows;
using Distrodeck.Application.Settings;
using Distrodeck.Presentation.Shell;

namespace Distrodeck.App.Services;

internal sealed class AppHost(SingleInstance instance) : IAppHost
{
    private static System.Windows.Application App => System.Windows.Application.Current;

    public void ApplyTheme(AppTheme theme) => App.ThemeMode = theme switch
    {
        AppTheme.Light => ThemeMode.Light,
        AppTheme.Dark => ThemeMode.Dark,
        _ => ThemeMode.System,
    };

    public void Restart()
    {
        instance.Dispose();
        Process.Start(new ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false })?.Dispose();
        App.Shutdown();
    }

    public void ExitForUpdate()
    {
        instance.Dispose();
        App.Shutdown();
    }
}
