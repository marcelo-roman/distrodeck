using CommunityToolkit.Mvvm.ComponentModel;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Tables;

public sealed partial class TableHeader(TableColumn column, int index) : ObservableObject
{
    private const string Ascending = "\uE70E", Descending = "\uE70D";

    public TableColumn Column { get; } = column;

    // The place in the cells of a row, whatever the order on the screen is.
    public int Index { get; } = index;
    public string Title => Column.Title;

    // The name identifies the row, so it is always the first.
    public bool CanMove => Index > 0;

    [ObservableProperty]
    public partial string Arrow { get; private set; } = "";

    [ObservableProperty]
    public partial string Description { get; private set; } = column.Title;

    public void Show(bool isSorted, bool isDescending)
    {
        var arrow = isDescending ? Descending : Ascending;
        var description = (isDescending ? Strings.SortedDescending : Strings.SortedAscending).With(Title);
        (Arrow, Description) = isSorted ? (arrow, description) : ("", Title);
    }
}
