using Distrodeck.Application.Commands;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Tools;

namespace Distrodeck.Application.Tools;

public sealed class ToolService(IToolGateway gateway, IVersionFeed feed, ISettingsStore settings, TimeProvider clock)
{
    private static readonly TimeSpan VersionsAge = TimeSpan.FromHours(6);

    private Dictionary<string, string> _latest = [];
    private DateTimeOffset? _versionsReadAt;

    public Task<IReadOnlyList<PackageUpdate>> GetPackageUpdatesAsync(string distribution) => gateway.GetPackageUpdatesAsync(distribution);

    public async Task RefreshVersionsAsync(bool isForced = false)
    {
        if (!isForced && clock.GetUtcNow() - _versionsReadAt < VersionsAge) return;
        var answers = await Task.WhenAll(ToolCatalog.All.Where(t => t.Source is not null).Select(async t => (t.Id, Version: await feed.GetLatestAsync(t.Source!))));
        var found = answers.Where(a => a.Version is not null).ToDictionary(a => a.Id, a => a.Version!);
        if (found.Count == 0) return;
        (_latest, _versionsReadAt) = (found, clock.GetUtcNow());
    }

    public IReadOnlyList<ToolStatus> GetTools(string distribution)
    {
        var installed = settings.Current.GetWorkspace(distribution).Tools.Where(t => !t.IsPackage).DistinctBy(t => t.Name).ToDictionary(t => t.Name);
        var catalog = ToolCatalog.All.Select(t => new ToolStatus(t, installed.GetValueOrDefault(t.Id), _latest.GetValueOrDefault(t.Id)));
        var others = installed.Values.Where(t => ToolCatalog.Find(t.Name) is null).OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase).Select(t => new ToolStatus(null, t));
        return [.. catalog, .. others];
    }

    public IReadOnlyList<InstalledTool> GetPackages(string distribution) => [.. settings.Current.GetWorkspace(distribution).Tools.Where(t => t.IsPackage)];

    public IReadOnlyList<TerminalStep> BuildInstall(string distribution, ToolStatus tool)
    {
        if (tool.Catalog is not { } catalog) throw new ArgumentException("Only a tool of the catalog can be installed.", nameof(tool));
        TerminalStep preparation = new(gateway.BuildPreparation(catalog.Id, settings.Current.GetWorkspace(distribution).Home), CommandTarget.Root, IsScript: true);
        return catalog.IsPackage ? [preparation] : [preparation, new(gateway.BuildInstallation(catalog.Id, ""), IsScript: true)];
    }

    public IReadOnlyList<TerminalStep> BuildUpdate(string distribution, ToolStatus tool)
    {
        if (tool is not { CanUpdate: true, Installed: { } installed }) throw new ArgumentException("This tool has no safe update.", nameof(tool));
        if (installed.UpdateCommand.Length > 0) return [new(installed.UpdateCommand)];
        var folder = installed.Path[..Math.Max(0, installed.Path.LastIndexOf('/'))];
        TerminalStep preparation = new(gateway.BuildPreparation(tool.Id, settings.Current.GetWorkspace(distribution).Home), CommandTarget.Root, IsScript: true);
        return [preparation, new(gateway.BuildInstallation(tool.Id, folder), OwnerOf(installed), IsScript: true)];
    }

    public IReadOnlyList<TerminalStep> BuildRemove(ToolStatus tool)
    {
        if (tool is not { CanRemove: true, Installed: { } installed }) throw new ArgumentException("This tool cannot be removed here.", nameof(tool));
        return [new(gateway.BuildRemoval(tool.Id, installed.Path), OwnerOf(installed), IsScript: true)];
    }

    public TerminalStep BuildPackageUpdate(params IReadOnlyList<string> packages) => new(gateway.BuildPackageUpdate(packages), CommandTarget.Root, IsScript: true);

    private static CommandTarget OwnerOf(InstalledTool tool) => tool.Origin == InstalledTool.UserOrigin ? CommandTarget.Linux : CommandTarget.Root;
}
