namespace Distrodeck.Domain.Snapshots;

public sealed record Snapshot(string Id, DateTime CreatedAt, string Distribution, string Root, long Bytes, long AddedBytes);

public sealed record SnapshotEntry(string Path, bool IsFolder, long Bytes)
{
    public string Name => Path[(Path.LastIndexOf('/') + 1)..];
}

public sealed record SnapshotProgress(double Fraction, long DoneBytes, long TotalBytes);

public sealed record SnapshotResult(long AddedBytes, bool HasUnreadFiles, IReadOnlyList<string> SkippedContainers);
