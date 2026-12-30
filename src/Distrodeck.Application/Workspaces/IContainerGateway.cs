using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Workspaces;

public interface IContainerGateway
{
    Task<IReadOnlyList<Container>> GetContainersAsync(string distribution);

    Task<IReadOnlyList<Container>> GetWslContainersAsync();

    // Tells one start of a container from another. Null when it is not running, empty when the engine does not say it.
    Task<string?> FindStartAsync(string distribution, ContainerEngine engine, string container);

    Task StartAsync(string distribution, ContainerEngine engine, string container);
    Task StopAsync(string distribution, ContainerEngine engine, string container);
}
