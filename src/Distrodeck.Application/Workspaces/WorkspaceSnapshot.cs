using Distrodeck.Domain.Tools;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Workspaces;

public sealed class WorkspaceSnapshot
{
    public string Home { get; set; } = "";
    public string ProjectsFolder { get; set; } = Domain.Workspaces.ProjectsFolder.Default;
    public DateTimeOffset? ReadAt { get; set; }
    public DateTime? ToolsReadAt { get; set; }
    public IReadOnlyList<Project> Projects { get; set; } = [];
    public IReadOnlyList<InstalledTool> Tools { get; set; } = [];
    public IReadOnlyList<ShellAlias> OwnAliases { get; set; } = [];
    public IReadOnlyList<ShellAlias> AllAliases { get; set; } = [];

    public string GetProjectsDirectory() => Domain.Workspaces.ProjectsFolder.Resolve(ProjectsFolder, Home);

    public string GetProjectDirectory(Project project) => $"{GetProjectsDirectory()}/{project.Path}";
}
