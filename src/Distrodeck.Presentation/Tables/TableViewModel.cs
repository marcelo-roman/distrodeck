using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Settings;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Tables;

public sealed partial class TableViewModel : ObservableObject
{
    private readonly TableHeader[] _original;
    private int? _sortedColumn;
    private bool _isDescending;
    private (int? Column, bool IsDescending) _defaultSort;
    private bool _isRestoring;
    private int _pageIndex;

    public TableViewModel(string nameTitle, params IReadOnlyList<TableColumn> columns)
    {
        _original = [.. columns.Prepend(new(nameTitle, 1.6, 220)).Select((c, index) => new TableHeader(c, index))];
        Headers = _original;
        Filters = [.. columns.Index().Where(c => c.Item.FilterLabel is not null).Select(c => new TableFilter(c.Item.FilterLabel!, c.Index))];
        foreach (var filter in Filters) filter.Changed += (_, _) => Restart();
    }

    public event EventHandler? Changed;

    public event EventHandler? PreferencesChanged;

    public static IReadOnlyList<int> PageSizes { get; } = [25, 50, 100];

    [ObservableProperty]
    public partial IReadOnlyList<TableHeader> Headers { get; private set; }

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
        init => _defaultSort = (_sortedColumn, _isDescending) = (value?.Column, value?.IsDescending ?? false);
    }

    public TablePreferences Preferences => new() { Columns = [.. Headers.Select(h => h.Index)], SortedColumn = _sortedColumn, IsDescending = _isDescending, PageSize = PageSize };

    // A choice made for other columns, by another version of the app, is left out.
    public void Restore(TablePreferences preferences)
    {
        if (!preferences.Columns.Order().SequenceEqual(Enumerable.Range(0, _original.Length)) || preferences.Columns[0] != 0) return;
        _isRestoring = true;
        Headers = [.. preferences.Columns.Select(index => _original[index])];
        if (preferences.SortedColumn is null || preferences.SortedColumn < _original.Length) (_sortedColumn, _isDescending) = (preferences.SortedColumn, preferences.IsDescending);
        if (PageSizes.Contains(preferences.PageSize)) PageSize = preferences.PageSize;
        _isRestoring = false;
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
        foreach (var header in Headers) header.Show(_sortedColumn == header.Index, _isDescending);
        foreach (var row in page) row.Show(Headers);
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
        Sort(header, _sortedColumn == header.Index ? !_isDescending : header.Column.StartsDescending);
    }

    public IReadOnlyList<ActionViewModel> ListActions(TableHeader header)
    {
        var position = PositionOf(header);
        List<ActionViewModel> actions =
        [
            new(Strings.SortAscending, Glyphs.Ascending, new RelayCommand(() => Sort(header, isDescending: false))),
            new(Strings.SortDescending, Glyphs.Descending, new RelayCommand(() => Sort(header, isDescending: true))),
        ];
        if (header.CanMove && position > 1) actions.Add(new(Strings.MoveColumnLeft, Glyphs.Left, new RelayCommand(() => Move(header, position - 1))));
        if (header.CanMove && position < Headers.Count - 1) actions.Add(new(Strings.MoveColumnRight, Glyphs.Right, new RelayCommand(() => Move(header, position + 1))));
        actions.Add(new(Strings.RestoreColumns, Glyphs.Reset, new RelayCommand(RestoreColumns)));
        return actions;
    }

    public void MoveBy(TableHeader header, int places) => Move(header, PositionOf(header) + places);

    public void MoveTo(TableHeader header, TableHeader target) => Move(header, PositionOf(target));

    private void Move(TableHeader header, int position)
    {
        if (!header.CanMove || position < 1 || position >= Headers.Count || position == PositionOf(header)) return;
        var headers = Headers.Where(h => h != header).ToList();
        headers.Insert(position, header);
        Headers = headers;
        Changed?.Invoke(this, EventArgs.Empty);
        PreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RestoreColumns()
    {
        Headers = _original;
        (_sortedColumn, _isDescending) = _defaultSort;
        Restart();
        PreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    private int PositionOf(TableHeader header) => Headers.ToList().IndexOf(header);

    private void Sort(TableHeader header, bool isDescending)
    {
        (_sortedColumn, _isDescending) = (header.Index, isDescending);
        Restart();
        PreferencesChanged?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand(CanExecute = nameof(HasPreviousPage))]
    private void PreviousPage() => GoTo(_pageIndex - 1);

    [RelayCommand(CanExecute = nameof(HasNextPage))]
    private void NextPage() => GoTo(_pageIndex + 1);

    private bool HasPreviousPage => _pageIndex > 0;
    private bool HasNextPage => _pageIndex < PageCount - 1;

    private void GoTo(int page)
    {
        _pageIndex = page;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Restart() => GoTo(0);

    private IEnumerable<RowViewModel> Sort(IEnumerable<RowViewModel> rows)
    {
        if (_sortedColumn is not { } column) return rows;
        var order = Comparer<IComparable>.Create(Compare);
        return _isDescending ? rows.OrderByDescending(r => ValueOf(r, column), order) : rows.OrderBy(r => ValueOf(r, column), order);
    }

    private static IComparable ValueOf(RowViewModel row, int column) => column == 0 ? row.NameOrder ?? row.Name : row.Cells[column - 1].SortValue ?? row.Cells[column - 1].Text;

    private static int Compare(IComparable first, IComparable second) =>
        first is string a && second is string b ? string.Compare(a, b, StringComparison.CurrentCultureIgnoreCase) : first.CompareTo(second);

    partial void OnPageSizeChanged(int value)
    {
        if (_isRestoring) return;
        Restart();
        PreferencesChanged?.Invoke(this, EventArgs.Empty);
    }
}
