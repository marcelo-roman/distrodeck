using System.Windows;
using System.Windows.Controls;

namespace Distrodeck.App.Controls;

public sealed class ToolbarPanel : Panel
{
    private const double SmallestSearch = 280, Gap = 8;

    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement child in InternalChildren) child.Measure(availableSize);
        var (search, filters) = (InternalChildren[0], InternalChildren[1]);
        if (!Fits(availableSize.Width)) return new(availableSize.Width, search.DesiredSize.Height + Gap + filters.DesiredSize.Height);
        search.Measure(new(SearchWidth(availableSize.Width), availableSize.Height));
        return new(availableSize.Width, Math.Max(search.DesiredSize.Height, filters.DesiredSize.Height));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (search, filters) = (InternalChildren[0], InternalChildren[1]);
        if (Fits(finalSize.Width))
        {
            var width = SearchWidth(finalSize.Width);
            search.Arrange(new(0, 0, width, finalSize.Height));
            filters.Arrange(new(finalSize.Width - filters.DesiredSize.Width, 0, filters.DesiredSize.Width, finalSize.Height));
        }
        else
        {
            search.Arrange(new(0, 0, finalSize.Width, search.DesiredSize.Height));
            filters.Arrange(new(0, search.DesiredSize.Height + Gap, finalSize.Width, filters.DesiredSize.Height));
        }

        return finalSize;
    }

    private bool Fits(double width) => SearchWidth(width) >= SmallestSearch;

    private double SearchWidth(double width)
    {
        var filters = InternalChildren[1].DesiredSize.Width;
        return filters == 0 ? width : Math.Max(0, width - filters - Gap);
    }
}
