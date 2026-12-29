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
    public string? Description { get; init; }
    public string? Detail { get; init; }
    public string? Badge { get; init; }

    public bool? IsActive { get; init; }
    public string? Status { get; init; }

    public IReadOnlyList<TableCell> Cells { get; init; } = [];

    public IReadOnlyList<object> Columns => [this, .. Cells];

    public string? Progress { get; init; }

    public ActionViewModel? MainAction { get; init; }
    public ICommand? PrimaryCommand { get; init; }
    public IReadOnlyList<ActionViewModel> Actions { get; init; } = [];
    public IReadOnlyList<ActionViewModel> MoreActions { get; init; } = [];

    public override string ToString() => Name;
}
