using System.Windows;
using Distrodeck.App.Services;
using Distrodeck.Application.Product;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.App.Views;

public partial class ErrorWindow : Window
{
    public ErrorWindow(string title, Exception error)
    {
        InitializeComponent();
        HelpText.Text = Strings.ErrorHelp.With(ProductInfo.Issues);
        Title = Heading.Text = title;
        Message.Text = ErrorDescriber.Describe(error);
        Details.Text = $"Distrodeck {typeof(ErrorWindow).Assembly.GetName().Version?.ToString(3)}, {Environment.OSVersion.VersionString}\n{error}";
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        WindowCorners.Round(this);
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        if (new WpfClipboard().TrySetText(Details.Text)) CopyButton.Content = Strings.Copied;
    }
}
