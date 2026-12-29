using Distrodeck.Application.Activity;
using Distrodeck.Domain.Activity;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslActivityGateway(WslCli cli) : IActivityGateway
{
    private static readonly TimeSpan LoadTimeout = TimeSpan.FromSeconds(10);

    public async Task<ActivitySnapshot> ReadAsync(string distribution)
    {
        var output = await cli.ReadScriptAsync(distribution, ShellScripts.ReadActivity);
        return new(ActivityParser.Processes(output), ContainerParser.Usage(output));
    }

    public async Task<DistributionLoad> MeasureAsync(string distribution) =>
        ActivityParser.Load(await cli.ReadScriptAsync(distribution, ShellScripts.ReadLoad, LoadTimeout));

    public async Task<PortsSnapshot> ReadPortsAsync(string distribution) =>
        ActivityParser.Ports(await cli.ReadScriptAsync(distribution, ShellScripts.ReadPorts, asRoot: true));

    public Task EndProcessesAsync(string distribution, IReadOnlyList<(int Id, string Name)> processes) =>
        cli.RunScriptAsync(distribution, ShellScripts.EndProcesses(processes));
}
