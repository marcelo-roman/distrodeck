namespace Distrodeck.Domain.Tools;

public sealed record InstalledTool(string Name, string Version, string Origin, string UpdateCommand)
{
    public const string UserOrigin = "user", SharedOrigin = "shared";

    public const string SystemOrigin = "system", PackageOrigin = "package";

    public string Path { get; init; } = "";

    public bool IsPackage => Origin == PackageOrigin;
}
