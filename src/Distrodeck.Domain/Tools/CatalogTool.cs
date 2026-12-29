namespace Distrodeck.Domain.Tools;

public sealed record CatalogTool(string Id, string Name, ToolCategory Category, string Site, VersionSource? Source = null)
{
    public bool IsPackage => Source is null;
}
