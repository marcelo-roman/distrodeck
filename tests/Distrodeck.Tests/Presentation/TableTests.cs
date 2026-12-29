using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Tests;

public sealed class TableTests
{
    private readonly TableViewModel _table = new("Name", new TableColumn("Size"), new TableColumn("Kind", FilterLabel: "Kind"));

    [Fact]
    public void Rows_are_split_in_pages()
    {
        var rows = CreateRows(60);
        Assert.Equal(25, _table.Arrange(rows).Count);
        Assert.False(_table.PreviousPageCommand.CanExecute(null));

        _table.NextPageCommand.Execute(null);
        _table.NextPageCommand.Execute(null);
        Assert.Equal(10, _table.Arrange(rows).Count);
        Assert.False(_table.NextPageCommand.CanExecute(null));

        Assert.Equal(3, _table.Arrange(CreateRows(3)).Count);
        Assert.False(_table.HasManyPages);
    }

    [Fact]
    public void Sorting_uses_the_value_and_not_the_text()
    {
        var rows = CreateRows(12);
        _table.SortByCommand.Execute(_table.Headers[1]);
        Assert.Equal(["n0", "n1", "n2"], _table.Arrange(rows).Take(3).Select(r => r.Name));
        _table.SortByCommand.Execute(_table.Headers[1]);
        Assert.Equal(["n11", "n10", "n9"], _table.Arrange(rows).Take(3).Select(r => r.Name));
        Assert.NotEmpty(_table.Headers[1].Arrow);
        Assert.Empty(_table.Headers[0].Arrow);
    }

    [Fact]
    public void Filter_offers_the_values_with_their_counts_and_goes_back_to_the_first_page()
    {
        var rows = CreateRows(60);
        var filter = Assert.Single(_table.Filters);
        _table.Arrange(rows);
        Assert.Equal(["even (30)", "odd (30)"], filter.Options.Skip(1).Select(o => o.Label));

        _table.NextPageCommand.Execute(null);
        filter.Selected = filter.Options[1];
        Assert.All(_table.Arrange(rows), r => Assert.Equal("even", r.Cells[1].Text));
        Assert.True(_table.IsFiltered);
        Assert.False(_table.PreviousPageCommand.CanExecute(null));

        _table.ClearFilters();
        Assert.False(_table.IsFiltered);
    }

    [Fact]
    public void Filter_whose_value_disappeared_shows_everything()
    {
        var filter = _table.Filters[0];
        _table.Arrange(CreateRows(10));
        filter.Selected = filter.Options[2];
        Assert.Equal("n0", Assert.Single(_table.Arrange(CreateRows(1))).Name);
        Assert.False(_table.IsFiltered);
    }

    [Theory]
    [InlineData(1000, 3)]
    [InlineData(340, 2)]
    [InlineData(100, 1)]
    public void Narrow_table_hides_the_last_columns_and_uses_the_whole_width(double width, int visible)
    {
        var widths = TableLayout.Distribute([.. _table.Headers.Select(h => h.Column)], width);
        Assert.Equal(visible, widths.Count(w => w > 0));
        Assert.Equal(width, widths.Sum(), 6);
    }

    [Fact]
    public void Moved_column_takes_its_cells_along_and_the_name_stays_first()
    {
        var (name, size, kind) = (_table.Headers[0], _table.Headers[1], _table.Headers[2]);
        _table.MoveTo(kind, size);
        Assert.Equal([name, kind, size], _table.Headers);
        var row = _table.Arrange(CreateRows(1))[0];
        Assert.Equal([row, row.Cells[1], row.Cells[0]], row.Columns);

        _table.MoveBy(kind, -1);
        _table.MoveBy(name, 1);
        Assert.Equal([name, kind, size], _table.Headers);

        _table.SortByCommand.Execute(size);
        Assert.Equal(["n0", "n1", "n2"], _table.Arrange(CreateRows(12)).Take(3).Select(r => r.Name));
    }

    [Fact]
    public void Choices_of_the_user_come_back()
    {
        var saved = 0;
        _table.PreferencesChanged += (_, _) => saved++;
        _table.MoveBy(_table.Headers[1], 1);
        _table.SortByCommand.Execute(_table.Headers[2]);
        _table.PageSize = 50;
        Assert.Equal(3, saved);

        var other = new TableViewModel("Name", new TableColumn("Size"), new TableColumn("Kind"));
        other.Restore(_table.Preferences);
        Assert.Equal(["Name", "Kind", "Size"], other.Headers.Select(h => h.Title));
        Assert.Equal("n0", other.Arrange(CreateRows(60))[0].Name);
        Assert.Equal(50, other.PageSize);
    }

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 0, 1 })]
    [InlineData(new[] { 1, 0, 2 })]
    [InlineData(new[] { 0, 1, 1 })]
    public void Choices_made_for_other_columns_are_ignored(int[] columns)
    {
        _table.Restore(new() { Columns = [.. columns], SortedColumn = 9 });
        Assert.Equal(["Name", "Size", "Kind"], _table.Headers.Select(h => h.Title));
        Assert.Equal(25, _table.Arrange(CreateRows(60)).Count);
    }

    [Fact]
    public void Menu_of_a_column_offers_what_it_can_do()
    {
        Assert.DoesNotContain(_table.ListActions(_table.Headers[0]), a => a.Label == Strings.MoveColumnRight);
        Assert.DoesNotContain(_table.ListActions(_table.Headers[1]), a => a.Label == Strings.MoveColumnLeft);
        _table.ListActions(_table.Headers[1]).Single(a => a.Label == Strings.MoveColumnRight).Command.Execute(null);
        Assert.Equal(["Name", "Kind", "Size"], _table.Headers.Select(h => h.Title));
        _table.ListActions(_table.Headers[1]).Single(a => a.Label == Strings.RestoreColumns).Command.Execute(null);
        Assert.Equal(["Name", "Size", "Kind"], _table.Headers.Select(h => h.Title));
    }

    private static List<RowViewModel> CreateRows(int count) =>
        [.. Enumerable.Range(0, count).Select(i => new RowViewModel { Key = $"{i}", Name = $"n{i}", Glyph = "", Cells = [new($"{i} KB", SortValue: i), new(i % 2 == 0 ? "even" : "odd")] })];
}
