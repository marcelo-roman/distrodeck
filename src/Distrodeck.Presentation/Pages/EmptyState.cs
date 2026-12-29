using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Pages;

public sealed record EmptyState(string Glyph, string Title, string Text = "", ActionViewModel? Action = null)
{
    public static EmptyState Reading { get; } = new(Glyphs.Progress, Strings.Reading) { IsReading = true };

    public Logo? Logo { get; init; }
    public bool IsReading { get; private init; }
}
