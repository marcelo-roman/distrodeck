using System.Windows;
using System.Windows.Media;

namespace Distrodeck.App.Controls;

public sealed class Meter : FrameworkElement
{
    public static readonly DependencyProperty ShareProperty = Register(nameof(Share), 0d);
    public static readonly DependencyProperty FillProperty = Register<Brush>(nameof(Fill), Brushes.SteelBlue);
    public static readonly DependencyProperty TrackProperty = Register<Brush>(nameof(Track), Brushes.Gray);

    public double Share { get => (double)GetValue(ShareProperty); set => SetValue(ShareProperty, value); }
    public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
    public Brush Track { get => (Brush)GetValue(TrackProperty); set => SetValue(TrackProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        var radius = ActualHeight / 2;
        drawing.DrawRoundedRectangle(Track, null, new(RenderSize), radius, radius);
        var width = Math.Clamp(Share, 0, 1) * ActualWidth;
        if (width >= 1) drawing.DrawRoundedRectangle(Fill, null, new(0, 0, Math.Max(width, ActualHeight), ActualHeight), radius, radius);
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) => DependencyProperty.Register(
        name, typeof(T), typeof(Meter), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
