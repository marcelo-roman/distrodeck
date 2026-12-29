using System.Windows;
using System.Windows.Controls;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.App.Controls;

public sealed class TableColumnsPanel : Panel
{
    private const double Gap = 16;

    public static readonly DependencyProperty TableProperty = DependencyProperty.Register(
        nameof(Table), typeof(TableViewModel), typeof(TableColumnsPanel), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public TableViewModel? Table { get => (TableViewModel?)GetValue(TableProperty); set => SetValue(TableProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        var height = 0d;
        foreach (var (cell, _, width) in Place(availableSize.Width))
        {
            cell.Measure(new(width, double.PositiveInfinity));
            height = Math.Max(height, cell.DesiredSize.Height);
        }

        return new(double.IsInfinity(availableSize.Width) ? 0 : availableSize.Width, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var (cell, left, width) in Place(finalSize.Width)) cell.Arrange(new(left, 0, width, finalSize.Height));
        return finalSize;
    }

    private IEnumerable<(UIElement Cell, double Left, double Width)> Place(double available)
    {
        if (Table is null || double.IsInfinity(available)) yield break;
        var widths = TableLayout.Distribute([.. Table.Headers.Select(h => h.Column)], available);
        var left = 0d;
        foreach (var (index, cell) in InternalChildren.Cast<UIElement>().Take(widths.Count).Index())
        {
            cell.IsEnabled = widths[index] > 0;
            yield return (cell, left, Math.Max(0, widths[index] - Gap));
            left += widths[index];
        }
    }
}
