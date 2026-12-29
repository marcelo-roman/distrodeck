using System.Windows;
using System.Windows.Controls;

namespace Distrodeck.App.Controls;

public sealed class ColumnsPanel : Panel
{
    public static readonly DependencyProperty MinColumnWidthProperty = Register(nameof(MinColumnWidth), 320d);
    public static readonly DependencyProperty MaxColumnsProperty = Register(nameof(MaxColumns), int.MaxValue);
    public static readonly DependencyProperty ColumnGapProperty = Register(nameof(ColumnGap), 0d);
    public static readonly DependencyProperty RowGapProperty = Register(nameof(RowGap), 0d);
    public static readonly DependencyProperty LeavesEmptyColumnsProperty = Register(nameof(LeavesEmptyColumns), false);

    public double MinColumnWidth { get => (double)GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public int MaxColumns { get => (int)GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }
    public double ColumnGap { get => (double)GetValue(ColumnGapProperty); set => SetValue(ColumnGapProperty, value); }
    public double RowGap { get => (double)GetValue(RowGapProperty); set => SetValue(RowGapProperty, value); }

    public bool LeavesEmptyColumns { get => (bool)GetValue(LeavesEmptyColumnsProperty); set => SetValue(LeavesEmptyColumnsProperty, value); }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsInfinity(availableSize.Width) ? MinColumnWidth : availableSize.Width;
        var (rows, columnWidth) = Divide(width);
        foreach (var child in rows.SelectMany(row => row)) child.Measure(new(columnWidth, double.PositiveInfinity));
        return new(width, rows.Sum(HeightOf) + RowGap * Math.Max(0, rows.Count - 1));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (rows, columnWidth) = Divide(finalSize.Width);
        var top = 0d;
        foreach (var row in rows)
        {
            var height = HeightOf(row);
            for (var i = 0; i < row.Length; i++) row[i].Arrange(new(i * (columnWidth + ColumnGap), top, columnWidth, height));
            top += height + RowGap;
        }

        return finalSize;
    }

    private (List<UIElement[]> Rows, double ColumnWidth) Divide(double width)
    {
        var children = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
        var columns = Math.Clamp((int)((width + ColumnGap) / (MinColumnWidth + ColumnGap)), 1, MaxColumns);
        if (!LeavesEmptyColumns) columns = Math.Clamp(children.Count, 1, columns);
        return ([.. children.Chunk(columns)], Math.Max(0, (width - ColumnGap * (columns - 1)) / columns));
    }

    private static double HeightOf(UIElement[] row) => row.Max(child => child.DesiredSize.Height);

    private static DependencyProperty Register<T>(string name, T defaultValue) => DependencyProperty.Register(
        name, typeof(T), typeof(ColumnsPanel), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsMeasure));
}
