using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Tables;

public sealed partial class TableViewModel : ObservableObject
{
    private int? _sortedColumn;
    private bool _isDescending;
    private int _pageIndex;

    public TableViewModel(string nameTitle, params IReadOnlyList<TableColumn> columns)
    {
        Headers = [.. columns.Prepend(new(nameTitle, 1.6, 220)).Select(c => new TableHeader(c))];
        Filters = [.. columns.Index().Where(c => c.Item.FilterLabel is not null).Select(c => new TableFilter(c.Item.FilterLabel!, c.Index))];
        foreach (var filter in Filters) filter.Changed += (_, _) => Restart();
    }

    public event EventHandler? Changed;

    public static IReadOnlyList<int> PageSizes { get; } = [25, 50, 100];

    public IReadOnlyList<TableHeader> Headers { get; }

    public double ActionsWidth { get; init; } = 130;

    public IReadOnlyList<TableFilter> Filters { get; }

    [ObservableProperty]
    public partial int PageSize { get; set; } = 25;

    [ObservableProperty]
    public partial string Summary { get; private set; } = "";

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    [NotifyPropertyChangedFor(nameof(HasManyPages))]
    public partial int PageCount { get; private set; } = 1;

    public bool HasManyPages => PageCount > 1;

    [ObservableProperty]
    public partial bool HasManyRows { get; private set; }

    public bool IsFiltered => Filters.Any(f => f.IsOn);

    public (int Column, bool IsDescending)? DefaultSort
    {
        init => (_sortedColumn, _isDescending) = (value?.Column, value?.IsDescending ?? false);
    }

    public IReadOnlyList<RowViewModel> Arrange(IReadOnlyList<RowViewModel> rows)
    {
        foreach (var filter in Filters) filter.Update(rows.Select(r => r.Cells));
        var found = Sort(rows.Where(r => Filters.All(f => f.Accepts(r.Cells)))).ToList();

        PageCount = Math.Max(1, (found.Count + PageSize - 1) / PageSize);
        _pageIndex = Math.Clamp(_pageIndex, 0, PageCount - 1);
        HasManyRows = found.Count > PageSizes[0];
        var page = found.Skip(_pageIndex * PageSize).Take(PageSize).ToList();
        Summary = page.Count == 0 ? "" : Strings.TableSummary.With(_pageIndex * PageSize + 1, _pageIndex * PageSize + page.Count, found.Count);
        for (var i = 0; i < Headers.Count; i++) Headers[i].Show(_sortedColumn == i, _isDescending);
        PreviousPageCommand.NotifyCanExecuteChanged();
        NextPageCommand.NotifyCanExecuteChanged();
        return page;
    }

    public void GoToStart() => _pageIndex = 0;

    public void ClearFilters()
    {
        foreach (var filter in Filters) filter.Clear();
        Restart();
    }

    [RelayCommand]
    private void SortBy(TableHeader header)
    {
        var column = Headers.ToList().IndexOf(header);
        (_isDescending, _sortedColumn) = (_sortedColumn == column && !_isDescending, column);
        Restart();
    }

    [RelayCommand(CanExecute = nameof(HasPreviousPage))]
    private void PreviousPage() => MoveTo(_pageIndex - 1);

    [RelayCommand(CanExecute = nameof(HasNextPage))]
    private void NextPage() => MoveTo(_pageIndex + 1);

    private bool HasPreviousPage => _pageIndex > 0;
    private bool HasNextPage => _pageIndex < PageCount - 1;

    private void MoveTo(int page)
    {
        _pageIndex = page;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Restart() => MoveTo(0);

    private IEnumerable<RowViewModel> Sort(IEnumerable<RowViewModel> rows)
    {
        if (_sortedColumn is not { } column) return rows;
        var order = Comparer<IComparable>.Create(Compare);
        return _isDescending ? rows.OrderByDescending(r => ValueOf(r, column), order) : rows.OrderBy(r => ValueOf(r, column), order);
    }

    private static IComparable ValueOf(RowViewModel row, int column) => column == 0 ? row.NameOrder ?? row.Name : row.Cells[column - 1].SortValue ?? row.Cells[column - 1].Text;

    private static int Compare(IComparable first, IComparable second) =>
        first is string a && second is string b ? string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase) : first.CompareTo(second);

    partial void OnPageSizeChanged(int value) => Restart();
}
