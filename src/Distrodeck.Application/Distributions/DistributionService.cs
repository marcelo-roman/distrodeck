using Distrodeck.Application.Audit;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Maintenance;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Distributions;

namespace Distrodeck.Application.Distributions;

public sealed class DistributionService(IDistributionGateway gateway, IDiskSpace diskSpace, IVirtualDisk virtualDisk, IMaintenanceGateway maintenance, ISettingsStore settings, AuditTrail audit, TimeProvider clock)
{
    private static readonly TimeSpan CatalogMaximumAge = TimeSpan.FromHours(1);

    private IReadOnlyList<OnlineDistribution> _catalog = [];
    private DateTimeOffset _catalogReadAt;

    public IReadOnlyList<Distribution> GetRegistered() => gateway.ReadRegistered();

    public async Task<IReadOnlyList<Distribution>> GetAllAsync(bool isVmRunning)
    {
        var registered = gateway.ReadRegistered();
        if (!isVmRunning) return registered;
        var running = await gateway.GetRunningNamesAsync();
        return [.. registered.Select(d => d with { IsRunning = running.Contains(d.Name) })];
    }

    public async Task<IReadOnlyList<OnlineDistribution>> GetOnlineCatalogAsync()
    {
        if (_catalog.Count > 0 && clock.GetUtcNow() - _catalogReadAt < CatalogMaximumAge) return _catalog;
        _catalog = await gateway.GetOnlineCatalogAsync();
        _catalogReadAt = clock.GetUtcNow();
        return _catalog;
    }

    public Task ShutdownAsync(bool isForced = false) => audit.TrackAsync(AuditAction.WslShutDown, "", () => TurnWslOffAsync(isForced));

    public Task RestartWslAsync(string name, bool isForced = false) => audit.TrackAsync(AuditAction.WslRestarted, "", async () =>
    {
        await TurnWslOffAsync(isForced);
        await gateway.StartAsync(name);
    });

    public Task StartAsync(Distribution distribution) =>
        audit.TrackAsync(AuditAction.DistributionStarted, distribution.Name, () => gateway.StartAsync(distribution.Name));

    public Task StopAsync(Distribution distribution) =>
        audit.TrackAsync(AuditAction.DistributionStopped, distribution.Name, () => gateway.TerminateAsync(distribution.Name));

    public Task RestartAsync(Distribution distribution) => audit.TrackAsync(AuditAction.DistributionRestarted, distribution.Name, async () =>
    {
        EnsureCanModify(distribution);
        await gateway.TerminateAsync(distribution.Name);
        await gateway.StartAsync(distribution.Name);
    });

    public Task CreateAsync(NewDistribution distribution) => audit.TrackAsync(AuditAction.DistributionCreated, distribution.Name, async () =>
    {
        EnsureNameIsValid(distribution.Name);
        await gateway.InstallAsync(distribution.OnlineId, distribution.Name);
        await gateway.CreateUserAsync(distribution.Name, distribution.User, distribution.Password);
        await gateway.SetDefaultUserAsync(distribution.Name, distribution.User);
    }, distribution.OnlineId);

    public Task CloneAsync(Distribution distribution, string newName) => audit.TrackAsync(AuditAction.DistributionCloned, newName, async () =>
    {
        EnsureCanModify(distribution);
        EnsureNameIsValid(newName);
        EnsureSpace(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), await gateway.GetUsedBytesAsync(distribution.Name));
        var user = await gateway.GetDefaultUserAsync(distribution.Name);
        await gateway.TerminateAsync(distribution.Name);
        await gateway.CloneAsync(distribution.Name, newName);
        await gateway.SetDefaultUserAsync(newName, user); // otherwise the clone opens as root
    }, distribution.Name);

    public Task SetDefaultAsync(Distribution distribution) => audit.TrackAsync(AuditAction.DefaultDistributionChanged, distribution.Name, () =>
    {
        EnsureCanModify(distribution);
        return gateway.SetDefaultAsync(distribution.Name);
    });

    // Copying the virtual disk itself needs WSL completely off: after a distribution stops, the virtual machine
    // keeps its disk open until it shuts down.
    public static bool ExportNeedsShutdown(string filePath) => BackupFormat.FromPath(filePath) == BackupFormat.VirtualDisk;

    public Task ExportAsync(Distribution distribution, string filePath) => audit.TrackAsync(AuditAction.DistributionExported, distribution.Name, async () =>
    {
        EnsureCanModify(distribution);
        if (ExportNeedsShutdown(filePath))
        {
            EnsureSpace(filePath, distribution.DiskBytes);
            await ReleaseDiskAsync(distribution);
        }
        else
        {
            await gateway.TerminateAsync(distribution.Name);
        }

        await gateway.ExportAsync(distribution.Name, filePath);
    }, filePath);

    public Task ImportAsync(string name, string filePath, bool inPlace = false) => audit.TrackAsync(AuditAction.DistributionImported, name, () =>
    {
        EnsureNameIsValid(name);
        return inPlace ? gateway.ImportInPlaceAsync(name, filePath) : gateway.ImportAsync(name, filePath);
    }, filePath);

    public Task<long> GetDiskCapacityAsync(Distribution distribution)
    {
        EnsureCanModify(distribution);
        return gateway.GetDiskCapacityAsync(distribution.Name);
    }

    public Task GrowDiskAsync(Distribution distribution, int gigabytes) => audit.TrackAsync(AuditAction.DiskGrown, distribution.Name, async () =>
    {
        if ((long)gigabytes << 30 <= await GetDiskCapacityAsync(distribution)) throw new ArgumentOutOfRangeException(nameof(gigabytes));
        await ReleaseDiskAsync(distribution);
        await gateway.ResizeDiskAsync(distribution.Name, gigabytes);
    }, $"{gigabytes} GB");

    public Task MoveAsync(Distribution distribution, string folder) => audit.TrackAsync(AuditAction.DistributionMoved, distribution.Name, async () =>
    {
        EnsureCanModify(distribution);
        if (!diskSpace.IsSameVolume(distribution.DiskPath, folder)) EnsureSpace(folder, distribution.DiskBytes);
        await ReleaseDiskAsync(distribution);
        await gateway.MoveAsync(distribution.Name, folder);
    }, folder);

    public Task CompactAsync(Distribution distribution) => audit.TrackAsync(AuditAction.DiskCompacted, distribution.Name, async () =>
    {
        EnsureCanModify(distribution);
        await maintenance.TrimAsync(distribution.Name);
        await ReleaseDiskAsync(distribution);
        await virtualDisk.CompactAsync(distribution.DiskPath);
    });

    public Task DeleteAsync(Distribution distribution) => audit.TrackAsync(AuditAction.DistributionDeleted, distribution.Name, async () =>
    {
        EnsureCanModify(distribution);
        await gateway.UnregisterAsync(distribution.Name);
        settings.Current.Forget(distribution.Name);
        settings.Save();
    }, distribution.DiskPath);

    private void EnsureNameIsValid(string name)
    {
        if (Distribution.ValidateName(name, gateway.ReadRegistered().Select(d => d.Name)) is { } error)
            throw new ArgumentException(error.ToString(), nameof(name));
    }

    private static void EnsureCanModify(Distribution distribution)
    {
        if (distribution.ManagedBy is { } owner) throw new ManagedDistributionException(owner);
    }

    private async Task TurnWslOffAsync(bool isForced = false)
    {
        audit.ExpectShutdown();
        await gateway.ShutdownAsync(isForced);
    }

    private async Task ReleaseDiskAsync(Distribution distribution)
    {
        await TurnWslOffAsync();
        await virtualDisk.WaitUntilReleasedAsync(distribution.DiskPath);
    }

    private void EnsureSpace(string path, long requiredBytes)
    {
        var free = diskSpace.GetVolume(path).FreeBytes;
        if (free < requiredBytes) throw new NotEnoughSpaceException(requiredBytes, free);
    }
}
