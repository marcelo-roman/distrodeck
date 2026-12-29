using CommunityToolkit.Mvvm.ComponentModel;

namespace Distrodeck.Presentation.Tables;

public sealed partial class TableHeader(TableColumn column) : ObservableObject
{
    private const string Ascending = "\uE70E", Descending = "\uE70D";

    public TableColumn Column { get; } = column;
    public string Title => Column.Title;

    [ObservableProperty]
    public partial string Arrow { get; private set; } = "";

    public void Show(bool isSorted, bool isDescending)
    {
        var arrow = isDescending ? Descending : Ascending;
        Arrow = isSorted ? arrow : "";
    }
}
