namespace Distrodeck.Application.Settings;

public sealed class TablePreferences
{
    public List<int> Columns { get; set; } = [];
    public int? SortedColumn { get; set; }
    public bool IsDescending { get; set; }
    public int PageSize { get; set; }
}
