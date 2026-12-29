using Distrodeck.Domain.Tools;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Workspaces;

public interface IWorkspaceGateway
{
    Task<string> GetHomeAsync(string distribution);
    Task<IReadOnlyList<Project>> GetProjectsAsync(string distribution, string folder);
    Task<IReadOnlyList<InstalledTool>> GetToolsAsync(string distribution);
    Task<IReadOnlyList<ShellAlias>> GetAllAliasesAsync(string distribution);
    Task<AliasFile> ReadAliasFileAsync(string distribution);
    Task WriteAliasFileAsync(string distribution, AliasFile file);
}
