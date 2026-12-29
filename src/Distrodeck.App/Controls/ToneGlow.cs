using System.Windows;
using System.Windows.Media;

namespace Distrodeck.App.Controls;

public sealed class ToneGlow : FrameworkElement
{
    public static readonly DependencyProperty GlyphProperty = DependencyProperty.Register(
        nameof(Glyph), typeof(string), typeof(ToneGlow), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RadiusProperty = DependencyProperty.Register(
        nameof(Radius), typeof(double), typeof(ToneGlow), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrengthProperty = DependencyProperty.Register(
        nameof(Strength), typeof(double), typeof(ToneGlow), new FrameworkPropertyMetadata(0.14, FrameworkPropertyMetadataOptions.AffectsRender));

    public ToneGlow() => IsHitTestVisible = false;

    public string? Glyph { get => (string?)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public double Radius { get => (double)GetValue(RadiusProperty); set => SetValue(RadiusProperty, value); }
    public double Strength { get => (double)GetValue(StrengthProperty); set => SetValue(StrengthProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        var color = Tones.Of(Glyph);
        var light = new RadialGradientBrush(color, Color.FromArgb(0, color.R, color.G, color.B))
        {
            Center = new(0.85, 0),
            GradientOrigin = new(0.85, 0),
            RadiusX = 0.9,
            RadiusY = 1,
            Opacity = Strength,
        };
        drawing.DrawRoundedRectangle(light, null, new(RenderSize), Radius, Radius);
    }
}
