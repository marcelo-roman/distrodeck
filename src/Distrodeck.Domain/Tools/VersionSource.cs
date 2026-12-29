namespace Distrodeck.Domain.Tools;

public enum VersionSourceKind { GitHub, Text, NodeLongSupport }

public sealed record VersionSource(VersionSourceKind Kind, string Address)
{
    public static VersionSource GitHub(string repository) => new(VersionSourceKind.GitHub, repository);
    public static VersionSource Text(string address) => new(VersionSourceKind.Text, address);
}
