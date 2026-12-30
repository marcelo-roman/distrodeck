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

    public async Task<string?> FindStartAsync(string distribution, ContainerEngine engine, string container)
    {
        if (engine is ContainerEngine.Wsl) return await FindWslStartAsync(container);
        var start = await cli.RunScriptAsync(distribution, ShellScripts.ReadContainerStart(engine.Command(), container), ListTimeout);
        return start.Trim() is { Length: > 0 } id ? id : null;
    }

    public Task StartAsync(string distribution, ContainerEngine engine, string container) => ChangeAsync(distribution, engine, "start", container);

    public Task StopAsync(string distribution, ContainerEngine engine, string container) => ChangeAsync(distribution, engine, "stop", container);

    private async Task<string?> FindWslStartAsync(string container)
    {
        var isRunning = (await GetWslContainersAsync()).Any(c => c.Name == container && c.IsRunning);
        return isRunning ? ContainerParser.WslStart(await RunWslcAsync(["container", "inspect", container], ListTimeout)) : null;
    }

    private Task ChangeAsync(string distribution, ContainerEngine engine, string action, string container) => engine == ContainerEngine.Wsl
        ? RunWslcAsync(["container", action, container], ChangeTimeout)
        : cli.RunInAsync(distribution, [engine.Command(), action, container], ChangeTimeout);

    private async Task<string> RunWslcAsync(string[] arguments, TimeSpan timeout) => _wslc.EnsureSuccess(await _wslc.RunAsync(arguments, timeout));
}
