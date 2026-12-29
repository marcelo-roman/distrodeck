using Distrodeck.Application.Backups;

namespace Distrodeck.Infrastructure.Wsl;

internal static class WslArguments
{
    public static string[] ListRunning { get; } = ["--list", "--running", "--quiet"];

    public static string[] Export(string name, string filePath, BackupFormat format) =>
        ["--export", name, filePath, "--format", format.WslName];

    public static string[] Import(string name, string folder, string filePath) =>
        BackupFormat.FromPath(filePath) == BackupFormat.VirtualDisk ? ["--import", name, folder, filePath, "--vhd"] : ["--import", name, folder, filePath];
}
