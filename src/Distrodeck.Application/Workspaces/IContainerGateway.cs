using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Workspaces;

public interface IContainerGateway
{
    Task<IReadOnlyList<Container>> GetContainersAsync(string distribution);

    Task<IReadOnlyList<Container>> GetWslContainersAsync();

    Task StartAsync(string distribution, ContainerEngine engine, string container);
    Task StopAsync(string distribution, ContainerEngine engine, string container);
}
