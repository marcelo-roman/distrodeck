using System.Windows.Media;
using Distrodeck.Presentation.Common;

namespace Distrodeck.App.Controls;

internal static class Tones
{
    private static readonly Color Blue = Color.FromRgb(0x2F, 0x81, 0xE0);
    private static readonly Color Sky = Color.FromRgb(0x14, 0x8F, 0xB8);
    private static readonly Color Teal = Color.FromRgb(0x12, 0x94, 0x86);
    private static readonly Color Green = Color.FromRgb(0x2C, 0x96, 0x47);
    private static readonly Color Amber = Color.FromRgb(0xB8, 0x7A, 0x0E);
    private static readonly Color Orange = Color.FromRgb(0xD8, 0x66, 0x1C);
    private static readonly Color Red = Color.FromRgb(0xE0, 0x4F, 0x4F);
    private static readonly Color Pink = Color.FromRgb(0xD4, 0x4C, 0x90);
    private static readonly Color Purple = Color.FromRgb(0x93, 0x6A, 0xE8);
    private static readonly Color Gray = Color.FromRgb(0x78, 0x82, 0x90);

    private static readonly Dictionary<string, Color> ByGlyph = new()
    {
        [Glyphs.Home] = Blue,
        [Glyphs.Distribution] = Orange,
        [Glyphs.Profile] = Purple,
        [Glyphs.Backup] = Teal,
        [Glyphs.Save] = Sky,
        [Glyphs.Activity] = Pink,
        [Glyphs.Port] = Blue,
        [Glyphs.Cleanup] = Teal,
        [Glyphs.Health] = Red,
        [Glyphs.Folder] = Amber,
        [Glyphs.Terminal] = Green,
        [Glyphs.Tools] = Orange,
        [Glyphs.Tag] = Pink,
        [Glyphs.Info] = Purple,
        [Glyphs.Container] = Sky,
        [Glyphs.Disk] = Purple,
        [Glyphs.Memory] = Blue,
        [Glyphs.Processor] = Green,
        [Glyphs.Progress] = Sky,
        [Glyphs.Success] = Green,
        [Glyphs.Warning] = Orange,
        [Glyphs.Play] = Green,
        [Glyphs.Notification] = Amber,
        [Glyphs.Power] = Green,
        [Glyphs.Keyboard] = Blue,
        [Glyphs.Globe] = Blue,
        [Glyphs.Code] = Purple,
        [Glyphs.Feedback] = Pink,
        [Glyphs.News] = Amber,
        [Glyphs.Search] = Blue,
        [Glyphs.Error] = Red,
        [Glyphs.Theme] = Pink,
        [Glyphs.Language] = Sky,
        [Glyphs.TextSize] = Purple,
        [Glyphs.OpenFolder] = Amber,
        [Glyphs.Reset] = Orange,
        [Glyphs.Log] = Teal,
    };

    public static Color Of(string? glyph) => ByGlyph.GetValueOrDefault(glyph ?? "", Gray);
}
