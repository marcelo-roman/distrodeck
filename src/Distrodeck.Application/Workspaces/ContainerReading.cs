using Distrodeck.Application.Errors;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Application.Workspaces;

// The containers of the engines that answer.
public sealed record ContainerReading(IReadOnlyList<Container> Containers, bool HasAnswered)
{
    public static async Task<ContainerReading> ReadAsync(IContainerGateway gateway, string? distribution, bool hasWslContainers)
    {
        var ofDistribution = distribution is null ? [] : await TryReadAsync(() => gateway.GetContainersAsync(distribution));
        var ofWsl = hasWslContainers ? await TryReadAsync(gateway.GetWslContainersAsync) : null;
        return new([.. ofDistribution ?? [], .. ofWsl ?? []], ofDistribution is not null);
    }

    private static async Task<IReadOnlyList<Container>?> TryReadAsync(Func<Task<IReadOnlyList<Container>>> read)
    {
        try
        {
            return await read();
        }
        catch (WslException)
        {
            return null;
        }
    }
}
