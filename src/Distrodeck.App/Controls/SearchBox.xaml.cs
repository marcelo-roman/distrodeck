using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Distrodeck.App.Controls;

public partial class SearchBox : UserControl
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
        nameof(Text), typeof(string), typeof(SearchBox), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    public static readonly DependencyProperty PromptProperty = DependencyProperty.Register(nameof(Prompt), typeof(string), typeof(SearchBox));

    public SearchBox() => InitializeComponent();

    public event EventHandler? MovedDown;
    public event EventHandler? Submitted;

    public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Prompt { get => (string)GetValue(PromptProperty); set => SetValue(PromptProperty, value); }

    public void FocusInput()
    {
        Input.Focus();
        Input.SelectAll();
    }

    private void OnInputKeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Down:
                MovedDown?.Invoke(this, EventArgs.Empty);
                break;
            case Key.Enter:
                Submitted?.Invoke(this, EventArgs.Empty);
                break;
            case Key.Escape when Text.Length > 0:
                Text = "";
                break;
            default:
                return;
        }

        e.Handled = true;
    }
}
