using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Tools;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslWorkspaceGateway(WslCli cli) : IWorkspaceGateway
{
    private static readonly TimeSpan ToolsTimeout = TimeSpan.FromSeconds(90);

    public async Task<string> GetHomeAsync(string distribution) =>
        (await cli.ReadScriptAsync(distribution, "echo \"$HOME\"")).Trim();

    public async Task<IReadOnlyList<Project>> GetProjectsAsync(string distribution, string folder) =>
        OutputParser.Projects(await cli.ReadScriptAsync(distribution, ShellScripts.ReadProjects(folder)));

    public async Task<IReadOnlyList<InstalledTool>> GetToolsAsync(string distribution) =>
        OutputParser.Tools(await cli.ReadScriptAsync(distribution, ShellScripts.ReadTools, ToolsTimeout));

    public async Task<IReadOnlyList<ShellAlias>> GetAllAliasesAsync(string distribution) =>
        OutputParser.AliasListing(await cli.ReadScriptAsync(distribution, ShellScripts.ListAliases));

    public async Task<AliasFile> ReadAliasFileAsync(string distribution) =>
        AliasFile.Parse(await cli.ReadScriptAsync(distribution, ShellScripts.ReadAliasFile));

    public Task WriteAliasFileAsync(string distribution, AliasFile file) =>
        cli.RunScriptAsync(distribution, ShellScripts.WriteAliasFile(file.ToText()));
}
