namespace Distrodeck.Presentation.Tables;

public enum TableCellKind { Text, Code, Tag }

public sealed record TableCell(string Text, TableCellKind Kind = TableCellKind.Text, IComparable? SortValue = null, IReadOnlyList<string>? FilterValues = null)
{
    public static TableCell Empty { get; } = new("");

    public IReadOnlyList<string> Values => FilterValues ?? (Text.Length > 0 ? [Text] : []);
}
