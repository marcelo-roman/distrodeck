using Distrodeck.Domain.Distributions;

namespace Distrodeck.Application.Distributions;

public interface IDistributionGateway
{
    IReadOnlyList<Distribution> ReadRegistered();
    Task<IReadOnlySet<string>> GetRunningNamesAsync();
    Task<IReadOnlyList<OnlineDistribution>> GetOnlineCatalogAsync();
    Task InstallAsync(string onlineId, string name);
    Task CreateUserAsync(string name, string user, string password);
    Task<string> GetDefaultUserAsync(string name);
    Task SetDefaultUserAsync(string name, string user);
    Task<long> GetUsedBytesAsync(string name);

    Task<long> GetDiskCapacityAsync(string name);
    Task ResizeDiskAsync(string name, int gigabytes);
    Task CloneAsync(string name, string newName);
    Task SetDefaultAsync(string name);
    Task StartAsync(string name);
    Task TerminateAsync(string name);
    Task ExportAsync(string name, string filePath);
    Task ImportAsync(string name, string filePath);
    Task ImportInPlaceAsync(string name, string filePath);
    Task MoveAsync(string name, string folder);
    Task UnregisterAsync(string name);
    Task ShutdownAsync(bool isForced = false);
}
