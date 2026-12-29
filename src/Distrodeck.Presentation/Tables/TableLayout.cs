namespace Distrodeck.Presentation.Tables;

public static class TableLayout
{
    public static IReadOnlyList<double> Distribute(IReadOnlyList<TableColumn> columns, double width)
    {
        var visible = columns.Count;
        while (visible > 1 && columns.Take(visible).Sum(c => c.MinimumWidth) > width) visible--;
        if (visible == 1) return [width, .. Enumerable.Repeat(0d, columns.Count - 1)];

        var shown = columns.Take(visible).ToList();
        var extra = (width - shown.Sum(c => c.MinimumWidth)) / shown.Sum(c => c.Share);
        return [.. columns.Select((c, index) => index < visible ? c.MinimumWidth + c.Share * extra : 0)];
    }
}
