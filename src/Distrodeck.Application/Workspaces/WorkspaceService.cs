using Distrodeck.Application.Audit;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Workspaces;

public sealed class WorkspaceService(IWorkspaceGateway gateway, ISettingsStore settings, AuditTrail audit, TimeProvider clock)
{
    public async Task RefreshAsync(string distribution)
    {
        var workspace = settings.Current.GetWorkspace(distribution);
        var home = gateway.GetHomeAsync(distribution);
        var projects = gateway.GetProjectsAsync(distribution, workspace.ProjectsFolder);
        var aliasFile = gateway.ReadAliasFileAsync(distribution);
        var allAliases = gateway.GetAllAliasesAsync(distribution);
        await Task.WhenAll(home, projects, aliasFile, allAliases);

        workspace.Home = await home;
        workspace.Projects = await projects;
        workspace.OwnAliases = [.. (await aliasFile).Aliases];
        workspace.AllAliases = await allAliases;
        settings.Save();
    }

    public async Task ChangeProjectsFolderAsync(string distribution, string folder)
    {
        settings.Current.GetWorkspace(distribution).ProjectsFolder = folder;
        await RefreshAsync(distribution);
    }

    public async Task RefreshToolsAsync(string distribution)
    {
        var tools = await gateway.GetToolsAsync(distribution);
        var workspace = settings.Current.GetWorkspace(distribution);
        workspace.Tools = tools;
        workspace.ToolsReadAt = clock.GetLocalNow().DateTime;
        settings.Save();
    }

    public Task SaveAliasAsync(string distribution, ShellAlias alias, string? previousName) =>
        audit.TrackAsync(AuditAction.AliasSaved, alias.Name, () => ChangeAliasesAsync(distribution, file => file.Set(alias, previousName)), alias.Command);

    public Task RemoveAliasAsync(string distribution, string name) =>
        audit.TrackAsync(AuditAction.AliasDeleted, name, () => ChangeAliasesAsync(distribution, file => file.Remove(name)));

    // Reads the file again before writing, so an edit made inside the distribution is not lost.
    private async Task ChangeAliasesAsync(string distribution, Action<AliasFile> change)
    {
        var file = await gateway.ReadAliasFileAsync(distribution);
        change(file);
        await gateway.WriteAliasFileAsync(distribution, file);
        settings.Current.GetWorkspace(distribution).OwnAliases = [.. file.Aliases];
        settings.Save();
    }
}
