namespace Distrodeck.Presentation.Tables;

public enum TableCellKind { Text, Code, Tag, Icons, Meter }

public sealed record TableCell(string Text, TableCellKind Kind = TableCellKind.Text, IComparable? SortValue = null, IReadOnlyList<string>? FilterValues = null)
{
    public static TableCell Empty { get; } = new("");

    // Shown in place of the text, which stays as what a screen reader says.
    public IReadOnlyList<TableIcon> Icons { get; init; } = [];

    // How much of the meter is full, from 0 to 1.
    public double Share { get; init; }
    public bool IsHigh { get; init; }

    public IReadOnlyList<string> Values => FilterValues ?? (Text.Length > 0 ? [Text] : []);
}
