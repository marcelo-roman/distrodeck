using System.Windows;
using System.Windows.Threading;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.App.Views;

public partial class SplashWindow : Window
{
    public SplashWindow()
    {
        InitializeComponent();
        Title = Status.Text = Strings.Starting.With("Distrodeck");
    }

    public async Task ShowAsync()
    {
        Show();
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowCorners.Round(this);
    }
}
