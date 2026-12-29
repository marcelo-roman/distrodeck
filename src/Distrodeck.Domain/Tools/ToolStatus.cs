namespace Distrodeck.Domain.Tools;

public sealed record ToolStatus(CatalogTool? Catalog, InstalledTool? Installed, string? LatestVersion = null)
{
    public string Id => Catalog?.Id ?? Installed!.Name;
    public string Name => Catalog?.Name ?? Installed!.Name;
    public bool IsInstalled => Installed is not null;

    public bool HasUpdate => CanUpdate && LatestVersion is not null && ToolVersion.IsNewer(LatestVersion, Installed!.Version);

    public bool IsMajorJump => HasUpdate && ToolVersion.IsMajorJump(LatestVersion!, Installed!.Version);

    public bool CanUpdate => Installed is { } tool && (tool.UpdateCommand.Length > 0 || CanReplace(tool));

    public bool CanInstall => Catalog is not null && Installed is null;

    public bool CanRemove => Catalog is not null && Installed?.Origin is InstalledTool.UserOrigin or InstalledTool.SharedOrigin or InstalledTool.SystemOrigin;

    private bool CanReplace(InstalledTool tool) => Catalog is { IsPackage: false } catalog && tool.Origin switch
    {
        InstalledTool.UserOrigin => true,
        InstalledTool.SharedOrigin => catalog.Id is not ("go" or "node" or "dotnet"),
        _ => false,
    };
}
