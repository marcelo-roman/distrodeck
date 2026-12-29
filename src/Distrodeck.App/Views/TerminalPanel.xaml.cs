using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Distrodeck.App.Controls;
using Distrodeck.App.Terminal;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.App.Views;

public partial class TerminalPanel : UserControl
{
    private const string MaximizeGlyph = "\uE740", RestoreGlyph = "\uE73F";

    private TerminalPanelViewModel? _panel;
    private TerminalBrowser? _browser;

    public TerminalPanel() => InitializeComponent();

    public void Attach(TerminalPanelViewModel panel, string cacheFolder)
    {
        DataContext = _panel = panel;
        BrowserHost.Content = _browser = new(panel, cacheFolder);
        _browser.FindRequested += (_, _) => OpenFind();
        _browser.Unavailable += (_, _) => (BrowserHost.Visibility, UnavailableText.Visibility) = (Visibility.Collapsed, Visibility.Visible);
    }

    public void Detach() => _browser?.Dispose();

    public void Show(bool isBrowserVisible)
    {
        if (_panel is null) return;
        BrowserHost.Visibility = isBrowserVisible && UnavailableText.Visibility is Visibility.Collapsed ? Visibility.Visible : Visibility.Hidden;
        (SizeButton.Content, SizeButton.ToolTip) = _panel.IsMaximized ? (RestoreGlyph, Strings.RestoreSize) : (MaximizeGlyph, Strings.Maximize);
        _ = _browser?.StartAsync();
    }

    public void FocusTerminal() => _browser?.FocusTerminal();

    private void OnTabSelected(object sender, SelectionChangedEventArgs e)
    {
        if (Tabs.SelectedItem is { } tab) Tabs.ScrollIntoView(tab);
    }

    private void OnChooseLog(object sender, RoutedEventArgs e) => RowMenu.Open((UIElement)sender, _panel?.LogActions ?? [], PlacementMode.Top);

    private void OnSave(object sender, RoutedEventArgs e) => _browser?.RequestText();

    private void OnClear(object sender, RoutedEventArgs e) => _browser?.Clear();

    private void OnFind(object sender, RoutedEventArgs e) => OpenFind();

    private void OpenFind()
    {
        FindBar.Visibility = Visibility.Visible;
        FindText.Focus();
        FindText.SelectAll();
    }

    private void OnCloseFind(object sender, RoutedEventArgs e) => CloseFind();

    private void CloseFind()
    {
        FindBar.Visibility = Visibility.Collapsed;
        FocusTerminal();
    }

    private void OnFindNext(object sender, RoutedEventArgs e) => _browser?.Find(FindText.Text, isBackwards: false);

    private void OnFindPrevious(object sender, RoutedEventArgs e) => _browser?.Find(FindText.Text, isBackwards: true);

    private void OnFindKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) CloseFind();
        else if (e.Key == Key.Enter) _browser?.Find(FindText.Text, Keyboard.Modifiers == ModifierKeys.Shift);
        else return;
        e.Handled = true;
    }
}
