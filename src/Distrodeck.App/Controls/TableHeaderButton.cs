using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.App.Controls;

// Sorts with a click and changes place when dragged. The keyboard does the same: Ctrl with an arrow moves the column, and the menu key lists all of it.
public sealed class TableHeaderButton : Button
{
    private const double DraggedOpacity = 0.4;

    private static readonly DependencyPropertyKey IsTargetKey = DependencyProperty.RegisterReadOnly(nameof(IsTarget), typeof(bool), typeof(TableHeaderButton), new PropertyMetadata(false));

    public static readonly DependencyProperty IsTargetProperty = IsTargetKey.DependencyProperty;

    public static readonly DependencyProperty TableProperty = DependencyProperty.Register(nameof(Table), typeof(TableViewModel), typeof(TableHeaderButton));

    private Point? _pressedAt;

    public TableHeaderButton() => AllowDrop = true;

    // Another column is over this one and takes its place when dropped.
    public bool IsTarget { get => (bool)GetValue(IsTargetProperty); private set => SetValue(IsTargetKey, value); }

    public TableViewModel? Table { get => (TableViewModel?)GetValue(TableProperty); set => SetValue(TableProperty, value); }

    private TableHeader? Header => DataContext as TableHeader;

    protected override void OnPreviewMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseLeftButtonDown(e);
        _pressedAt = e.GetPosition(this);
    }

    protected override void OnPreviewMouseMove(MouseEventArgs e)
    {
        base.OnPreviewMouseMove(e);
        if (e.LeftButton != MouseButtonState.Pressed || _pressedAt is not { } start || Header is not { CanMove: true } header) return;
        var distance = e.GetPosition(this) - start;
        if (Math.Abs(distance.X) < SystemParameters.MinimumHorizontalDragDistance) return;
        _pressedAt = null;
        Drag(header);
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        OpenMenu(PlacementMode.MousePoint);
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (TryRunKey(e.Key == Key.System ? e.SystemKey : e.Key)) e.Handled = true;
        else base.OnKeyDown(e);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        IsTarget = FindDragged(e) is not null;
        e.Effects = IsTarget ? DragDropEffects.Move : DragDropEffects.None;
        e.Handled = true;
    }

    protected override void OnDragLeave(DragEventArgs e) => IsTarget = false;

    protected override void OnDrop(DragEventArgs e)
    {
        IsTarget = false;
        if (FindDragged(e) is { } dragged) Table!.MoveTo(dragged, Header!);
        e.Handled = true;
    }

    private void Drag(TableHeader header)
    {
        if (IsMouseCaptured) ReleaseMouseCapture(); // the button keeps the pointer, and the drag needs it
        Opacity = DraggedOpacity;
        DragDrop.DoDragDrop(this, new DataObject(typeof(TableHeader), header), DragDropEffects.Move);
        Opacity = 1;
    }

    // Only a column of the same table, and never over the name, which stays first.
    private TableHeader? FindDragged(DragEventArgs e) =>
        e.Data.GetData(typeof(TableHeader)) is TableHeader dragged && Header is { CanMove: true } target && dragged != target && Table?.Headers.Contains(dragged) == true ? dragged : null;

    private bool TryRunKey(Key key)
    {
        if (Table is not { } table || Header is not { } header) return false;
        if (key == Key.Apps || (key == Key.F10 && Keyboard.Modifiers == ModifierKeys.Shift)) OpenMenu(PlacementMode.Bottom);
        else if (Keyboard.Modifiers == ModifierKeys.Control && key is Key.Left or Key.Right) table.MoveBy(header, key == Key.Left ? -1 : 1);
        else return false;
        return true;
    }

    private void OpenMenu(PlacementMode placement)
    {
        if (Table is { } table && Header is { } header) RowMenu.Open(this, table.ListActions(header), placement);
    }
}
