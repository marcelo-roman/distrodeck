using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Distrodeck.App.Services;

internal static partial class TrayIconFactory
{
    private const int Size = 32;
    private const float LetterLeft = 8;
    private const float LetterRight = 25;
    private const float LetterTop = 6;
    private const float LetterHeight = 20;

    private static readonly (float Top, float Bottom)[] Layers = [(6, 12), (14, 18), (20, 26)];

    public static Icon Create(TrayState state)
    {
        using var bitmap = new Bitmap(Size, Size);
        Draw(bitmap, ColorOf(state));
        var handle = bitmap.GetHicon();
        using var temporary = Icon.FromHandle(handle);
        var icon = (Icon)temporary.Clone();
        DestroyIcon(handle);
        return icon;
    }

    private static Color ColorOf(TrayState state) => state switch
    {
        TrayState.On => Color.FromArgb(46, 160, 67),
        TrayState.Busy => Color.FromArgb(232, 120, 23),
        TrayState.Silent => Color.FromArgb(196, 43, 28),
        _ => Color.Gray,
    };

    private static void Draw(Bitmap bitmap, Color color)
    {
        using var graphics = Graphics.FromImage(bitmap);
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var background = new SolidBrush(color);
        using var tile = new GraphicsPath();
        tile.AddRoundedRectangle(new RectangleF(0, 0, Size, Size), new SizeF(14, 14));
        graphics.FillPath(background, tile);
        foreach (var (top, bottom) in Layers) FillLayer(graphics, top, bottom);
    }

    private static void FillLayer(Graphics graphics, float top, float bottom)
    {
        using var letter = new GraphicsPath();
        letter.AddArc(LetterRight - LetterHeight, LetterTop, LetterHeight, LetterHeight, -90, 180);
        letter.AddLine(LetterLeft, LetterTop + LetterHeight, LetterLeft, LetterTop);
        letter.CloseFigure();
        graphics.SetClip(new RectangleF(0, top, Size, bottom - top));
        graphics.FillPath(Brushes.White, letter);
        graphics.ResetClip();
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DestroyIcon(IntPtr handle);
}
