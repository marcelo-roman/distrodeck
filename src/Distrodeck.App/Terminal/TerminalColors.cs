using System.Windows.Media;

namespace Distrodeck.App.Terminal;

public static class TerminalColors
{
    public static SolidColorBrush Background { get; } = Create(0x0C, 0x0C, 0x0C);
    public static SolidColorBrush Text { get; } = Create(0xD6, 0xD6, 0xD6);

    public static string ToCss(SolidColorBrush brush) => $"#{brush.Color.R:x2}{brush.Color.G:x2}{brush.Color.B:x2}";

    private static SolidColorBrush Create(byte red, byte green, byte blue)
    {
        var brush = new SolidColorBrush(Color.FromRgb(red, green, blue));
        brush.Freeze();
        return brush;
    }
}
