namespace Distrodeck.Domain.Maintenance;

public sealed record CleanupItem(string Id, long Bytes)
{
    public const int IdleProjectDays = 30;
    private const string ProjectPrefix = "node_modules:";

    public string? ProjectPath => Id.StartsWith(ProjectPrefix, StringComparison.Ordinal) ? Id[ProjectPrefix.Length..] : null;

    public bool IsClutter => Id == "zone-identifier";

    public bool NeedsRoot => Id is "apt" or "journal";
}

public sealed record CleanupReport(IReadOnlyList<CleanupItem> Items, long UsedBytes);
