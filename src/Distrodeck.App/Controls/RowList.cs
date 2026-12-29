using System.Collections;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.App.Controls;

public sealed class RowList : ListBox
{
    private const int MaximumInColumns = 200;

    private object? _page;

    public RowList() => DataContextChanged += (_, _) => SetResourceReference(ItemsPanelProperty, ChoosePanel());

    public void FocusFirstRow()
    {
        if (!HasItems) return;
        SelectedIndex = 0;
        ScrollIntoView(SelectedItem);
        UpdateLayout();
        (ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
    }

    protected override void OnItemsSourceChanged(IEnumerable oldValue, IEnumerable newValue)
    {
        var offset = FindScroll(this)?.VerticalOffset ?? 0;
        var isSamePage = ReferenceEquals(_page, DataContext);
        _page = DataContext;
        base.OnItemsSourceChanged(oldValue, newValue);
        SetResourceReference(ItemsPanelProperty, ChoosePanel());
        Dispatcher.BeginInvoke(() => FindScroll(this)?.ScrollToVerticalOffset(isSamePage ? offset : 0), DispatcherPriority.Loaded);
    }

    private string ChoosePanel()
    {
        if (Items.Count > MaximumInColumns || DataContext is ListPageViewModel { Table: not null }) return "RowsInOneColumn";
        return Items.Groups?.Count > 1 ? "RowsInColumns" : "RowsThatFill";
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.OriginalSource is ListBoxItem { DataContext: RowViewModel row } item && TryRunKey(e.Key, item, row)) e.Handled = true;
        base.OnKeyDown(e);
    }

    private static bool TryRunKey(Key key, ListBoxItem item, RowViewModel row)
    {
        if (key == Key.Enter)
        {
            row.PrimaryCommand?.Execute(null);
            return true;
        }

        var opensMenu = key == Key.Apps || (key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift);
        if (!opensMenu) return false;
        RowMenu.Open(item, row.Actions.Concat(row.MoreActions), PlacementMode.Bottom);
        return true;
    }

    protected override void OnMouseDoubleClick(MouseButtonEventArgs e)
    {
        base.OnMouseDoubleClick(e);
        if (e.ChangedButton == MouseButton.Left && FindRow(e.OriginalSource) is { } row) row.PrimaryCommand?.Execute(null);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (FindRow(e.OriginalSource) is { } row) RowMenu.Open(this, row.Actions.Concat(row.MoreActions), PlacementMode.MousePoint);
    }

    private static ScrollViewer? FindScroll(DependencyObject parent)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? FindScroll(child)) is { } scroll) return scroll;
        }

        return null;
    }

    private RowViewModel? FindRow(object source)
    {
        for (var element = source as DependencyObject; element is Visual && element != this; element = VisualTreeHelper.GetParent(element))
        {
            if (element is ButtonBase) return null;
            if (element is ListBoxItem item) return item.DataContext as RowViewModel;
        }

        return null;
    }
}
