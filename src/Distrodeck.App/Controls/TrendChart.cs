using System.Windows;
using System.Windows.Media;
using Distrodeck.Presentation.Home;

namespace Distrodeck.App.Controls;

public sealed class TrendChart : FrameworkElement
{
    public static readonly DependencyProperty SeriesProperty = Register<ChartSeries?>(nameof(Series), null);
    public static readonly DependencyProperty StrokeProperty = Register<Brush>(nameof(Stroke), Brushes.SteelBlue);
    public static readonly DependencyProperty GridBrushProperty = Register<Brush>(nameof(GridBrush), Brushes.Gray);

    public ChartSeries? Series { get => (ChartSeries?)GetValue(SeriesProperty); set => SetValue(SeriesProperty, value); }
    public Brush Stroke { get => (Brush)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public Brush GridBrush { get => (Brush)GetValue(GridBrushProperty); set => SetValue(GridBrushProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        var (width, height) = (ActualWidth, ActualHeight);
        var gridPen = new Pen(GridBrush, 1);
        for (var line = 0; line <= 2; line++)
        {
            var y = Math.Round((height - 1) * line / 2) + 0.5;
            drawing.DrawLine(gridPen, new(0, y), new(width, y));
        }

        if (Series is not { Values.Count: > 1 } series) return;
        var step = width / (series.Capacity - 1);
        Point[] points = [.. series.Values.Select((value, i) => new Point(
            width - (series.Values.Count - 1 - i) * step,
            height - 1 - Math.Clamp(value / series.Maximum, 0, 1) * (height - 2)))];

        drawing.PushOpacity(0.18);
        drawing.DrawGeometry(Stroke, null, Shape([new(points[0].X, height), .. points, new(width, height)], isFilled: true));
        drawing.Pop();
        drawing.DrawGeometry(null, new Pen(Stroke, 1.75), Shape(points, isFilled: false));
    }

    private static StreamGeometry Shape(IReadOnlyList<Point> points, bool isFilled)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            context.BeginFigure(points[0], isFilled, isClosed: isFilled);
            context.PolyLineTo([.. points.Skip(1)], isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        return geometry;
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) => DependencyProperty.Register(
        name, typeof(T), typeof(TrendChart), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
