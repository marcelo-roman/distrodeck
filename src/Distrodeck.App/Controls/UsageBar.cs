using System.Windows;
using System.Windows.Media;

namespace Distrodeck.App.Controls;

public sealed class UsageBar : FrameworkElement
{
    private const double BarWidth = 22, Gap = 2, Radius = 4;

    public static readonly DependencyProperty InUseProperty = Register(nameof(InUse), 0d);
    public static readonly DependencyProperty IdleProperty = Register(nameof(Idle), 0d);
    public static readonly DependencyProperty MaximumProperty = Register(nameof(Maximum), 1d);
    public static readonly DependencyProperty InUseBrushProperty = Register<Brush>(nameof(InUseBrush), Brushes.SteelBlue);
    public static readonly DependencyProperty IdleBrushProperty = Register<Brush>(nameof(IdleBrush), Brushes.Chocolate);
    public static readonly DependencyProperty BaselineBrushProperty = Register<Brush>(nameof(BaselineBrush), Brushes.Gray);

    public double InUse { get => (double)GetValue(InUseProperty); set => SetValue(InUseProperty, value); }
    public double Idle { get => (double)GetValue(IdleProperty); set => SetValue(IdleProperty, value); }
    public double Maximum { get => (double)GetValue(MaximumProperty); set => SetValue(MaximumProperty, value); }
    public Brush InUseBrush { get => (Brush)GetValue(InUseBrushProperty); set => SetValue(InUseBrushProperty, value); }
    public Brush IdleBrush { get => (Brush)GetValue(IdleBrushProperty); set => SetValue(IdleBrushProperty, value); }
    public Brush BaselineBrush { get => (Brush)GetValue(BaselineBrushProperty); set => SetValue(BaselineBrushProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        drawing.DrawRectangle(Brushes.Transparent, null, new(RenderSize));
        drawing.DrawRectangle(BaselineBrush, null, new(0, ActualHeight - 1, ActualWidth, 1));

        var height = ActualHeight - 1;
        var used = Math.Clamp(InUse / Maximum, 0, 1) * height;
        var idle = Math.Clamp(Idle / Maximum, 0, 1) * height;
        var left = (ActualWidth - BarWidth) / 2;
        if (used >= 1) DrawSegment(drawing, InUseBrush, left, height - used, used, isTop: idle < 1);
        if (idle >= 1) DrawSegment(drawing, IdleBrush, left, height - used - idle, Math.Max(1, used >= 1 ? idle - Gap : idle), isTop: true);
    }

    private static void DrawSegment(DrawingContext drawing, Brush brush, double x, double y, double height, bool isTop)
    {
        drawing.PushClip(new RectangleGeometry(new(x, y, BarWidth, height)));
        var radius = isTop ? Math.Min(Radius, height) : 0;
        drawing.DrawRoundedRectangle(brush, null, new(x, y, BarWidth, height + radius), radius, radius);
        drawing.Pop();
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) => DependencyProperty.Register(
        name, typeof(T), typeof(UsageBar), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
