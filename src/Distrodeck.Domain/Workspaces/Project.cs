namespace Distrodeck.Domain.Workspaces;

public sealed record Project(string Path, string Branch, IReadOnlyList<string>? Commands = null)
{
    public IReadOnlyList<string> Languages { get; init; } = [];

    public DateTimeOffset? LastUsedAt { get; init; }

    public bool IsRepository => Branch.Length > 0;
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
    public string Group => Path.Contains('/') ? Path[..Path.LastIndexOf('/')] : "";
}
