using Distrodeck.Presentation.Pages;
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

    private static List<RowViewModel> CreateRows(int count) =>
        [.. Enumerable.Range(0, count).Select(i => new RowViewModel { Key = $"{i}", Name = $"n{i}", Glyph = "", Cells = [new($"{i} KB", SortValue: i), new(i % 2 == 0 ? "even" : "odd")] })];
}
