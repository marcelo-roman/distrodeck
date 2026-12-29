using Distrodeck.Domain.Activity;

namespace Distrodeck.Application.Activity;

public interface IActivityGateway
{
    Task<ActivitySnapshot> ReadAsync(string distribution);
    Task<DistributionLoad> MeasureAsync(string distribution);
    Task<PortsSnapshot> ReadPortsAsync(string distribution);

    Task EndProcessesAsync(string distribution, IReadOnlyList<(int Id, string Name)> processes);
}
