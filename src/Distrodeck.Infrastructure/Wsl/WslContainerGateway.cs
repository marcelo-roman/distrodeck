using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Infrastructure.Wsl;

internal sealed class WslContainerGateway(WslCli cli) : IContainerGateway
{
    private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(25);
    private static readonly TimeSpan ChangeTimeout = TimeSpan.FromMinutes(1);
    private static readonly string WslcPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "WSL", "wslc.exe");

    private readonly WslProgram _wslc = new(WslcPath);

    public async Task<IReadOnlyList<Container>> GetContainersAsync(string distribution) =>
        ContainerParser.Containers(await cli.ReadScriptAsync(distribution, ShellScripts.ReadContainers, ListTimeout));

    public async Task<IReadOnlyList<Container>> GetWslContainersAsync() =>
        File.Exists(WslcPath) ? ContainerParser.WslContainers(await RunWslcAsync(["container", "list", "--all", "--format", "json"], ListTimeout)) : [];

    public Task StartAsync(string distribution, ContainerEngine engine, string container) => ChangeAsync(distribution, engine, "start", container);

    public Task StopAsync(string distribution, ContainerEngine engine, string container) => ChangeAsync(distribution, engine, "stop", container);

    private Task ChangeAsync(string distribution, ContainerEngine engine, string action, string container) => engine == ContainerEngine.Wsl
        ? RunWslcAsync(["container", action, container], ChangeTimeout)
        : cli.RunInAsync(distribution, [engine.Command(), action, container], ChangeTimeout);

    private async Task<string> RunWslcAsync(string[] arguments, TimeSpan timeout) => _wslc.EnsureSuccess(await _wslc.RunAsync(arguments, timeout));
}
