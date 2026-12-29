using Distrodeck.Application.Activity;
using Distrodeck.Domain.Activity;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslActivityGateway(WslCli cli) : IActivityGateway
{
    public async Task<ActivitySnapshot> ReadAsync(string distribution)
    {
        var processes = cli.RunScriptAsync(distribution, ShellScripts.ReadActivity);
        var containers = cli.RunScriptAsync(distribution, ShellScripts.ReadContainerUsage);
        return new(ActivityParser.Processes(await processes), ContainerParser.Usage(await containers));
    }

    public async Task<DistributionLoad> MeasureAsync(string distribution) =>
        ActivityParser.Load(await cli.RunScriptAsync(distribution, ShellScripts.ReadLoad));

    public async Task<PortsSnapshot> ReadPortsAsync(string distribution) =>
        ActivityParser.Ports(await cli.RunScriptAsync(distribution, ShellScripts.ReadPorts, asRoot: true));

    public Task EndProcessAsync(string distribution, int id, string name) =>
        cli.RunScriptAsync(distribution, ShellScripts.EndProcess(id, name));
}
