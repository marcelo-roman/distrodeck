using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Distrodeck.Presentation.Pages;

namespace Distrodeck.App.Controls;

internal static class RowMenu
{
    private const double MenuFontSize = 14;

    public static void Open(UIElement target, IEnumerable<ActionViewModel> actions, PlacementMode placement)
    {
        // A menu inherits the font of its target, and the "more options" button uses the icon font, which has no letters.
        var menu = new ContextMenu
        {
            PlacementTarget = target,
            Placement = placement,
            FontFamily = SystemFonts.MessageFontFamily,
            FontSize = MenuFontSize,
        };
        foreach (var action in actions)
        {
            var icon = new TextBlock { Text = action.Glyph, Style = (Style)target.FindGlyphStyle() };
            menu.Items.Add(new MenuItem { Header = action.Label, Icon = icon, Command = action.Command });
        }

        menu.IsOpen = menu.HasItems;
    }

    private static object FindGlyphStyle(this UIElement target) => ((FrameworkElement)target).FindResource("GlyphText");
}

public sealed class MoreButton : Button
{
    protected override void OnClick()
    {
        base.OnClick();
        if (DataContext is RowViewModel row) RowMenu.Open(this, row.MoreActions, PlacementMode.Bottom);
    }
}
