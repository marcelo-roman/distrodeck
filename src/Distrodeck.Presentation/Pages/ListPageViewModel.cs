using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Pages;

public abstract partial class ListPageViewModel : PageViewModel
{
    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial bool IsFilterOn { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<RowViewModel> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial RowViewModel? SelectedRow { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HeaderMainAction))]
    public partial EmptyState? EmptyState { get; private set; }

    [ObservableProperty]
    public partial string Subtitle { get; protected set; } = "";

    public TableViewModel? Table
    {
        get;
        protected init
        {
            field = value;
            if (value is not null) value.Changed += (_, _) => Refresh();
        }
    }

    public abstract string SearchPrompt { get; }

    public virtual string? FilterLabel => null;
    public ActionViewModel? MainAction { get; protected init; }

    public virtual ActionViewModel? HeaderMainAction => EmptyState?.Action == MainAction ? null : MainAction;

    [ObservableProperty]
    public partial IReadOnlyList<ActionViewModel> HeaderActions { get; protected set; } = [];

    public sealed override void Refresh()
    {
        var selectedKey = SelectedRow?.Key;
        IReadOnlyList<RowViewModel> rows = [.. BuildRows()];
        Rows = Table?.Arrange(rows) ?? rows;
        SelectedRow = Rows.FirstOrDefault(r => r.Key == selectedKey);
        EmptyState = Rows.Count > 0 ? null : DescribeNoRows();
        Subtitle = DescribePage();
    }

    protected abstract IEnumerable<RowViewModel> BuildRows();
    protected abstract EmptyState DescribeEmpty();

    protected virtual bool HasData => true;

    private EmptyState DescribeNoRows()
    {
        if (!HasData || (SearchText.Length == 0 && Table?.IsFiltered != true)) return DescribeEmpty();
        return Table is { IsFiltered: true } table ? DescribeFiltered(table) : DescribeNothingFound();
    }

    private static EmptyState DescribeFiltered(TableViewModel table) =>
        new(Glyphs.Search, Strings.NothingFound, Action: Action(Strings.ClearFilters, Glyphs.Clear, new RelayCommand(table.ClearFilters)));

    protected virtual EmptyState DescribeNothingFound() => new(Glyphs.Search, Strings.NothingFound, Strings.NothingFoundText,
        Action(Strings.ClearSearch, Glyphs.Clear, new RelayCommand(() => SearchText = "")));

    protected virtual string DescribePage() => "";

    protected bool Matches(params ReadOnlySpan<string?> texts) => Formatting.Matches(SearchText, texts);

    protected static ActionViewModel Action(string label, string glyph, ICommand command) => new(label, glyph, command);

    partial void OnSearchTextChanged(string value)
    {
        Table?.GoToStart();
        Refresh();
    }

    partial void OnIsFilterOnChanged(bool value) => Refresh();
}
