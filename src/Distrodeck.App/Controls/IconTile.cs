using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;

namespace Distrodeck.App.Controls;

public enum IconTileKind { Plain, Tinted, Vivid }

public sealed class IconTile : FrameworkElement
{
    private const double GlyphShare = 0.5, LettersShare = 0.44, LogoShare = 0.62, RadiusShare = 0.24, TintOpacity = 0.14;

    private static readonly Typeface GlyphFont = new(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface TextFont = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Color LettersBackground = Color.FromRgb(0x5B, 0x66, 0x77);
    private static readonly Dictionary<string, ImageSource?> Images = [];

    public static readonly DependencyProperty GlyphProperty = Register<string?>(nameof(Glyph), null);
    public static readonly DependencyProperty LettersProperty = Register<string?>(nameof(Letters), null);
    public static readonly DependencyProperty LogoProperty = Register<Logo?>(nameof(Logo), null);
    public static readonly DependencyProperty ImageProperty = Register<string?>(nameof(Image), null);
    public static readonly DependencyProperty KindProperty = Register(nameof(Kind), IconTileKind.Tinted);

    public string? Glyph { get => (string?)GetValue(GlyphProperty); set => SetValue(GlyphProperty, value); }
    public string? Letters { get => (string?)GetValue(LettersProperty); set => SetValue(LettersProperty, value); }
    public Logo? Logo { get => (Logo?)GetValue(LogoProperty); set => SetValue(LogoProperty, value); }
    public string? Image { get => (string?)GetValue(ImageProperty); set => SetValue(ImageProperty, value); }
    public IconTileKind Kind { get => (IconTileKind)GetValue(KindProperty); set => SetValue(KindProperty, value); }

    protected override void OnRender(DrawingContext drawing)
    {
        var area = new Rect(RenderSize);
        if (Logo is null or Presentation.Common.Logo.Linux && Image is { } path && Load(path) is { } image) drawing.DrawImage(image, area);
        else if (Logo is { } logo && TryFindResource($"Logo.{logo}") is LogoDrawing shape) DrawLogo(drawing, shape, area);
        else if (Letters is not null) DrawLetters(drawing, Letters, area);
        else if (Glyph is not null) DrawGlyph(drawing, Glyph, area);
    }

    private static void DrawLogo(DrawingContext drawing, LogoDrawing logo, Rect area)
    {
        var radius = area.Width * RadiusShare;
        drawing.DrawRoundedRectangle(new SolidColorBrush(logo.Background), null, area, radius, radius);

        var scale = area.Width * LogoShare / LogoDrawing.Side;
        var margin = area.Width * (1 - LogoShare) / 2;
        drawing.PushTransform(new MatrixTransform(scale, 0, 0, scale, margin, margin));
        drawing.DrawGeometry(Brushes.White, null, logo.Shape);
        drawing.Pop();
    }

    private void DrawLetters(DrawingContext drawing, string letters, Rect area)
    {
        var radius = area.Width * RadiusShare;
        drawing.DrawRoundedRectangle(new SolidColorBrush(LettersBackground), null, area, radius, radius);
        DrawCentered(drawing, letters, TextFont, area.Width * LettersShare, Brushes.White, area);
    }

    private void DrawGlyph(DrawingContext drawing, string glyph, Rect area)
    {
        var color = Tones.Of(glyph);
        var radius = area.Width * RadiusShare;
        if (Kind == IconTileKind.Tinted) drawing.DrawRoundedRectangle(new SolidColorBrush(color) { Opacity = TintOpacity }, null, area, radius, radius);
        if (Kind == IconTileKind.Vivid) drawing.DrawRoundedRectangle(new LinearGradientBrush(color, Darken(color), 60), null, area, radius, radius);

        var size = Kind == IconTileKind.Plain ? area.Width : area.Width * GlyphShare;
        var foreground = Kind == IconTileKind.Vivid ? Brushes.White : new SolidColorBrush(color);
        DrawCentered(drawing, glyph, GlyphFont, size, foreground, area);
    }

    private void DrawCentered(DrawingContext drawing, string value, Typeface font, double size, Brush foreground, Rect area)
    {
        var text = new FormattedText(value, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, font, size, foreground, VisualTreeHelper.GetDpi(this).PixelsPerDip);
        drawing.DrawText(text, new((area.Width - text.Width) / 2, (area.Height - text.Height) / 2));
    }

    private static Color Darken(Color color) => Color.FromRgb((byte)(color.R * 0.72), (byte)(color.G * 0.72), (byte)(color.B * 0.72));

    private static ImageSource? Load(string path)
    {
        if (Images.TryGetValue(path, out var known)) return known;
        try
        {
            // Read at once and closed, because the file is deleted together with its distribution.
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Images[path] = BitmapDecoder.Create(file, BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames.MaxBy(f => f.PixelWidth);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FormatException)
        {
            return Images[path] = null;
        }
    }

    private static DependencyProperty Register<T>(string name, T defaultValue) => DependencyProperty.Register(
        name, typeof(T), typeof(IconTile), new FrameworkPropertyMetadata(defaultValue, FrameworkPropertyMetadataOptions.AffectsRender));
}
