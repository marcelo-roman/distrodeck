namespace Distrodeck.Presentation.Tables;

public sealed record TableColumn(string Title, double Share = 1, double MinimumWidth = 120, string? FilterLabel = null);
