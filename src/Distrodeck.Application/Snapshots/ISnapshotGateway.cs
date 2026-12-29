using Distrodeck.Domain.Snapshots;

namespace Distrodeck.Application.Snapshots;

public interface ISnapshotGateway
{
    Task PrepareAsync(string distribution);
    Task ConnectAsync(string distribution, SnapshotAccess access);
    Task<SnapshotResult> CreateAsync(string distribution, SnapshotAccess access, IProgress<SnapshotProgress> progress);

    Task StopAsync(string distribution);

    Task MaintainAsync(string distribution, SnapshotAccess access);
    Task<IReadOnlyList<Snapshot>> GetAllAsync(string distribution, SnapshotAccess access);
    Task<IReadOnlyList<SnapshotEntry>> GetEntriesAsync(string distribution, SnapshotAccess access, string snapshotId, string folder);

    Task<string> RestoreAsync(string distribution, SnapshotAccess access, string snapshotId, SnapshotEntry entry, bool toOriginalPlace);
}
