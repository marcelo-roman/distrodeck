namespace Distrodeck.Application.Backups;

public sealed record BackupFormat(string WslName)
{
    public static readonly BackupFormat VirtualDisk = new("vhd");
    public static readonly BackupFormat CompressedArchive = new("tar.gz");
    public static readonly BackupFormat Archive = new("tar");

    public static BackupFormat FromPath(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".vhdx" => VirtualDisk,
        ".gz" => CompressedArchive,
        _ => Archive,
    };
}
