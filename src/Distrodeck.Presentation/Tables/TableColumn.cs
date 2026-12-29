namespace Distrodeck.Presentation.Tables;

public sealed record TableColumn(string Title, double Share = 1, double MinimumWidth = 120, string? FilterLabel = null)
{
    // For what people look for from the largest or the latest.
    public bool StartsDescending { get; init; }
}
