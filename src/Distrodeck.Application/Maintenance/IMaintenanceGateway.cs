using Distrodeck.Domain.Maintenance;

namespace Distrodeck.Application.Maintenance;

public interface IMaintenanceGateway
{
    Task<CleanupReport> FindReclaimableAsync(string distribution, string projectsFolder);
    Task CleanAsync(string distribution, CleanupItem item, string projectsFolder);

    Task TrimAsync(string distribution);
    Task<IReadOnlyDictionary<string, string>> ReadHealthAsync(string distribution);
    Task RepairAsync(string distribution, HealthTopic topic);
}
