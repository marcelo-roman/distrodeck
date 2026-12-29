using System.Windows.Media;

namespace Distrodeck.App.Controls;

public sealed class LogoDrawing
{
    public const double Side = 24;

    public Color Background { get; set; }
    public Geometry Shape { get; set; } = Geometry.Empty;
}
