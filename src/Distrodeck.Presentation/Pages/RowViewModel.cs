using System.Windows.Input;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Tables;

namespace Distrodeck.Presentation.Pages;

public sealed record ActionViewModel(string Label, string Glyph, ICommand Command)
{
    public override string ToString() => Label;
}

public sealed class RowViewModel
{
    public required string Key { get; init; }
    public required string Name { get; init; }
    public IComparable? NameOrder { get; init; }
    public required string Glyph { get; init; }

    public Logo? Logo { get; init; }

    public string? Image { get; init; }
    public string Group { get; init; } = "";
    public string? Code { get; init; }

    // What the pointer shows over the name of a row of a table.
    public string Hint { get => field ?? Name; init; }
    public string? Description { get; init; }
    public string? Detail { get; init; }
    public string? Badge { get; init; }

    public bool? IsActive { get; init; }
    public string? Status { get; init; }

    public IReadOnlyList<TableCell> Cells { get; init; } = [];

    // The cells in the order of the columns on the screen.
    public IReadOnlyList<object> Columns { get => field ?? [this, .. Cells]; private set; }

    public string? Progress { get; init; }

    public ActionViewModel? MainAction { get; init; }
    public ICommand? PrimaryCommand { get; init; }
    public IReadOnlyList<ActionViewModel> Actions { get; init; } = [];
    public IReadOnlyList<ActionViewModel> MoreActions { get; init; } = [];

    public void Show(IReadOnlyList<TableHeader> headers) => Columns = [.. headers.Select(h => h.Index == 0 ? (object)this : Cells[h.Index - 1])];

    public override string ToString() => Name;
}
