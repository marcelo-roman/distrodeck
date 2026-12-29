using Distrodeck.Application.Audit;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Distributions;

public sealed class TemplateService(IWorkspaceGateway workspaces, WorkspaceService workspaceService, ITemplateFiles files, ISettingsStore settings, AuditTrail audit)
{
    public async Task SaveAsync(string distribution, string path)
    {
        await workspaceService.RefreshToolsAsync(distribution);
        var aliases = (await workspaces.ReadAliasFileAsync(distribution)).Aliases;
        var packages = settings.Current.GetWorkspace(distribution).Tools.Where(t => t.IsPackage).Select(t => t.Name);
        files.Save(path, new([.. aliases], [.. packages]));
    }

    public EnvironmentTemplate Load(string path) => files.Load(path);

    public async Task<TerminalStep?> ApplyAsync(string distribution, EnvironmentTemplate template)
    {
        await audit.TrackAsync(AuditAction.TemplateApplied, distribution, () => AddAliasesAsync(distribution, template));
        return template.BuildInstallScript() is { } script ? new(script, CommandTarget.Root) : null;
    }

    private async Task AddAliasesAsync(string distribution, EnvironmentTemplate template)
    {
        var file = await workspaces.ReadAliasFileAsync(distribution);
        var existing = file.Aliases.Select(a => a.Name).ToHashSet();
        var missing = template.Aliases.Where(a => !existing.Contains(a.Name) && AliasFile.Validate(a.Name, a.Command) is null).ToList();
        foreach (var alias in missing) file.Set(alias);
        if (missing.Count > 0) await workspaces.WriteAliasFileAsync(distribution, file);
    }
}
