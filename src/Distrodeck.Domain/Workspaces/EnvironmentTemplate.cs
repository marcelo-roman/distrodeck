namespace Distrodeck.Domain.Workspaces;

public sealed record EnvironmentTemplate(IReadOnlyList<ShellAlias> Aliases, IReadOnlyList<string> Packages)
{
    // Installs the packages this distribution offers and skips the others. Template files may come from anyone,
    // so names that are not plain package names are dropped before they reach a shell.
    public string? BuildInstallScript()
    {
        var names = Packages.Where(p => PackageName.IsValid(p)).ToList();
        return names.Count == 0 ? null :
            $"apt-get update; ok=; for p in {string.Join(' ', names)}; do apt-cache show $p >/dev/null 2>&1 && ok=\"$ok $p\"; done; apt-get install $ok";
    }
}
