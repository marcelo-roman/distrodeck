using Distrodeck.Application.Maintenance;

namespace Distrodeck.Infrastructure.Machine;

internal sealed class VolumeInfo : IDiskSpace
{
    public VolumeSpace GetVolume(string path)
    {
        var drive = new DriveInfo(Root(path));
        return new(drive.AvailableFreeSpace, drive.TotalSize);
    }

    public bool IsSameVolume(string first, string second) => Root(first).Equals(Root(second), StringComparison.OrdinalIgnoreCase);

    private static string Root(string path) => Path.GetPathRoot(Path.GetFullPath(path))!;
}
