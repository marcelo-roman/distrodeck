using Distrodeck.Application.Tools;
using Distrodeck.Domain.Tools;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslToolGateway(WslCli cli) : IToolGateway
{
    private static readonly TimeSpan UpdatesTimeout = TimeSpan.FromMinutes(3);

    public async Task<IReadOnlyList<PackageUpdate>> GetPackageUpdatesAsync(string distribution) =>
        OutputParser.PackageUpdates(await cli.ReadScriptAsync(distribution, ShellScripts.ReadPackageUpdates, UpdatesTimeout, asRoot: true));

    public string BuildPreparation(string tool, string home) => ShellScripts.PrepareTool(Check(tool), home);
    public string BuildInstallation(string tool, string folder) => ShellScripts.InstallTool(Check(tool), folder);
    public string BuildRemoval(string tool, string path) => ShellScripts.RemoveTool(Check(tool), path);

    public string BuildPackageUpdate(IReadOnlyList<string> packages)
    {
        if (packages.FirstOrDefault(p => !PackageName.IsValid(p)) is { } invalid) throw new ArgumentException($"Not the name of a package: {invalid}", nameof(packages));
        return ShellScripts.UpdatePackages(packages);
    }

    private static string Check(string tool) =>
        ToolCatalog.Find(tool) is null ? throw new ArgumentException($"Not in the catalog: {tool}", nameof(tool)) : tool;
}
