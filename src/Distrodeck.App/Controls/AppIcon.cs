using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Distrodeck.App.Controls;

public static class AppIcon
{
    private const int SmallSize = 32;

    private static readonly IReadOnlyList<BitmapFrame> Frames = BitmapDecoder
        .Create(new Uri("pack://application:,,,/Distrodeck;component/app.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad)
        .Frames;

    public static ImageSource Small { get; } = Frames.First(f => f.PixelWidth == SmallSize);

    public static ImageSource Large { get; } = Frames.MaxBy(f => f.PixelWidth)!;
}
