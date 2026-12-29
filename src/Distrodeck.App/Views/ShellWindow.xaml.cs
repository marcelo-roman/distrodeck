using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Distrodeck.Application.Product;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.App.Views;

public partial class ShellWindow : Window
{
    private const double ExpandedPane = 248, CompactPane = 48, CompactBelow = 940, SmallestPage = 220, SmallestTerminal = 160;

    private readonly ShellViewModel _shell;
    private bool _isSynchronizing;

    public ShellWindow(ShellViewModel shell, AppEdition edition)
    {
        DataContext = _shell = shell;
        InitializeComponent();
        ShowCurrentPage();
        Terminal.Attach(shell.Terminal, edition.CacheFolder);

        shell.PropertyChanged += OnShellChanged;
        shell.Terminal.PropertyChanged += OnTerminalChanged;
        Closed += (_, _) =>
        {
            shell.LeaveForm();
            shell.PropertyChanged -= OnShellChanged;
            shell.Terminal.PropertyChanged -= OnTerminalChanged;
            Terminal.Detach();
        };
        SizeChanged += (_, e) =>
        {
            if (!e.WidthChanged) return;
            SetPane(isExpanded: ActualWidth >= CompactBelow);
            TerminalLabel.Visibility = ActualWidth >= CompactBelow ? Visibility.Visible : Visibility.Collapsed;
        };
        // A maximized window with custom chrome extends past the screen by the size of its resize border.
        StateChanged += (_, _) => Root.Margin = new(WindowState == WindowState.Maximized ? 7 : 0);
        Loaded += async (_, _) =>
        {
            ArrangeTerminal();
            await shell.InitializeAsync();
        };
    }

    public FormResult? ShowForm(FormRequest request)
    {
        var focused = Keyboard.FocusedElement;
        var form = _shell.OpenForm(request);
        var wait = new DispatcherFrame();
        form.Closed += (_, _) => wait.Continue = false;
        Dispatcher.PushFrame(wait);
        focused?.Focus();
        return form.Result;
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ShellViewModel.IsSearchOpen) or nameof(ShellViewModel.Form)) ArrangeTerminal();
        if (e.PropertyName is not (nameof(ShellViewModel.CurrentPage) or nameof(ShellViewModel.Form))) return;
        ShowCurrentPage();
        AnimatePage();
    }

    private void OnTerminalChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(TerminalPanelViewModel.IsOpen) or nameof(TerminalPanelViewModel.IsMaximized))) return;
        ArrangeTerminal();
        if (_shell.Terminal.IsOpen) Terminal.FocusTerminal();
        else MainMenu.Focus();
    }

    private void ArrangeTerminal()
    {
        var isShown = _shell.Terminal.IsOpen && _shell.IsPageVisible;
        var isMaximized = isShown && _shell.Terminal.IsMaximized;
        TerminalArea.Visibility = isShown ? Visibility.Visible : Visibility.Collapsed;
        Splitter.Visibility = isShown && !isMaximized ? Visibility.Visible : Visibility.Collapsed;
        PageArea.Visibility = isMaximized ? Visibility.Collapsed : Visibility.Visible;
        PageRow.Height = isMaximized ? GridLength.Auto : new(1, GridUnitType.Star);
        TerminalRow.Height = isMaximized ? new(1, GridUnitType.Star) : new(isShown ? LimitHeight(_shell.Terminal.Height) : 0);
        if (isShown) Terminal.Show(isBrowserVisible: !_shell.IsSearchOpen);
    }

    private double LimitHeight(double height) => Math.Max(SmallestTerminal, Math.Min(height, Work.ActualHeight - SmallestPage));

    private void OnTerminalResized(object sender, DragCompletedEventArgs e)
    {
        _shell.Terminal.Height = LimitHeight(TerminalRow.ActualHeight);
        ArrangeTerminal();
    }

    private void OnWorkResized(object sender, SizeChangedEventArgs e)
    {
        if (e.HeightChanged) ArrangeTerminal();
    }

    private void ShowCurrentPage()
    {
        _isSynchronizing = true;
        foreach (var menu in new[] { MainMenu, FooterMenu })
            menu.SelectedIndex = menu.Items.IndexOf(_shell.CurrentPage);
        _isSynchronizing = false;
    }

    private void OnPageSelected(object sender, SelectionChangedEventArgs e)
    {
        if (!_isSynchronizing && ((Selector)sender).SelectedItem is PageViewModel page) _shell.CurrentPage = page;
    }

    private void OnPageClick(object sender, MouseButtonEventArgs e)
    {
        if (ItemsControl.ContainerFromElement((ItemsControl)sender, (DependencyObject)e.OriginalSource) is not null) _shell.LeaveForm();
    }

    private void AnimatePage()
    {
        if (!SystemParameters.ClientAreaAnimation) return;
        var duration = TimeSpan.FromMilliseconds(180);
        var easing = new CubicEase { EasingMode = EasingMode.EaseOut };
        var offset = new TranslateTransform();
        PageHost.RenderTransform = offset;
        offset.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(16, 0, duration) { EasingFunction = easing });
        PageHost.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, duration));
    }

    private void OnTogglePane(object sender, RoutedEventArgs e) => SetPane(isExpanded: Pane.Width < ExpandedPane);

    private void SetPane(bool isExpanded) => Pane.Width = isExpanded ? ExpandedPane : CompactPane;

    private void OnShortcut(object sender, KeyEventArgs e)
    {
        if (TryRunShortcut(e.Key)) e.Handled = true;
    }

    private bool TryRunShortcut(Key key)
    {
        if (key == Key.Escape && _shell.IsSearchOpen) return Run(_shell.CloseSearchCommand);
        if (Keyboard.Modifiers != ModifierKeys.Control) return false;
        if (Terminal.IsKeyboardFocusWithin) return false;
        if (key == Key.K) return Run(_shell.OpenSearchCommand);
        if (_shell.IsSearchOpen) return false;
        if (key == Key.J) return Run(_shell.Terminal.ToggleCommand);
        if (key is >= Key.D1 and <= Key.D9) _shell.OpenPageAt(key - Key.D1);
        else if (key == Key.F) FindSearchable(PageHost)?.FocusSearch();
        else return false;
        return true;
    }

    private static bool Run(ICommand command)
    {
        command.Execute(null);
        return true;
    }

    private static ISearchable? FindSearchable(DependencyObject parent)
    {
        if (parent is ISearchable searchable) return searchable;
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            if (FindSearchable(VisualTreeHelper.GetChild(parent, i)) is { } found) return found;
        }

        return null;
    }

    private void OnSearchVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if ((bool)e.NewValue) Dispatcher.BeginInvoke(GlobalSearch.FocusInput, DispatcherPriority.Input);
        else if (_shell.IsPageVisible) MainMenu.Focus();
        else PageHost.MoveFocus(new(FocusNavigationDirection.First));
    }

    private void OnSearchBackdropClick(object sender, MouseButtonEventArgs e) => _shell.CloseSearchCommand.Execute(null);

    private void OnResultClick(object sender, MouseButtonEventArgs e) => RunSelectedResult();

    private void OnResultKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        RunSelectedResult();
        e.Handled = true;
    }

    private void RunSelectedResult() => _shell.RunSearchResultCommand.Execute(null);

    protected override void OnInitialized(EventArgs e)
    {
        base.OnInitialized(e);
        GlobalSearch.Submitted += (_, _) => RunSelectedResult();
        GlobalSearch.MovedDown += (_, _) =>
        {
            if (!Results.HasItems) return;
            Results.SelectedIndex = Math.Min(1, Results.Items.Count - 1);
            Results.UpdateLayout();
            (Results.ItemContainerGenerator.ContainerFromIndex(Results.SelectedIndex) as ListBoxItem)?.Focus();
        };
    }
}
