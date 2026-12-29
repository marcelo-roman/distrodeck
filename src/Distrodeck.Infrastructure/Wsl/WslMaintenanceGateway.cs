using Distrodeck.Application.Maintenance;
using Distrodeck.Domain.Maintenance;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslMaintenanceGateway(WslCli cli) : IMaintenanceGateway
{
    private static readonly TimeSpan ScanTimeout = TimeSpan.FromMinutes(3);
    private static readonly TimeSpan CleanTimeout = TimeSpan.FromMinutes(15);

    public async Task<CleanupReport> FindReclaimableAsync(string distribution, string projectsFolder) =>
        ActivityParser.Cleanup(await cli.ReadScriptAsync(distribution, ShellScripts.ReadCleanup(projectsFolder), ScanTimeout));

    public Task CleanAsync(string distribution, CleanupItem item, string projectsFolder) =>
        cli.RunScriptAsync(distribution, ShellScripts.Clean(item.Id, projectsFolder), CleanTimeout, item.NeedsRoot);

    public Task TrimAsync(string distribution) => cli.RunScriptAsync(distribution, "fstrim /", CleanTimeout, asRoot: true);

    public async Task<IReadOnlyDictionary<string, string>> ReadHealthAsync(string distribution) =>
        ActivityParser.Facts(await cli.ReadScriptAsync(distribution, ShellScripts.ReadHealth));

    public Task RepairAsync(string distribution, HealthTopic topic) =>
        cli.RunScriptAsync(distribution, ShellScripts.Repair(topic), asRoot: true);
}
