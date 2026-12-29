using System.Windows;
using Distrodeck.App.Views;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.App.Services;

internal sealed class WindowManager(IServiceProvider services)
{
    public ShellWindow? Window { get; private set; }
    public bool IsOpen => Window is not null;
    public bool IsActive => Window?.IsActive == true;

    public void Show()
    {
        if (Window is null)
        {
            Window = services.GetRequiredService<ShellWindow>();
            Window.Closed += (_, _) => Window = null;
        }

        Window.Show();
        if (Window.WindowState == WindowState.Minimized) Window.WindowState = WindowState.Normal;
        Window.Activate();
    }
}
