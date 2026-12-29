using System.Text;
using Distrodeck.Application.Errors;
using Distrodeck.Application.Maintenance;
using Distrodeck.Infrastructure.Desktop;
using Distrodeck.Infrastructure.Settings;

namespace Distrodeck.Infrastructure.Machine;

internal sealed class VirtualDisk(TimeProvider clock) : IVirtualDisk
{
    private static readonly TimeSpan ReleaseTimeout = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan ReleaseCheckInterval = TimeSpan.FromMilliseconds(500);

    public async Task WaitUntilReleasedAsync(string path)
    {
        for (var deadline = clock.GetUtcNow() + ReleaseTimeout; IsInUse(path); await Task.Delay(ReleaseCheckInterval))
        {
            if (clock.GetUtcNow() > deadline) throw new DiskInUseException();
        }
    }

    public async Task CompactAsync(string path)
    {
        Directory.CreateDirectory(AppPaths.Data);
        var script = Path.Combine(AppPaths.Data, "compact.diskpart");
        await File.WriteAllTextAsync(script, BuildScript(path), Ascii.IsValid(path) ? Encoding.ASCII : Encoding.Unicode);
        try
        {
            await WindowsShell.RunElevatedAsync("diskpart.exe", "/s", script);
        }
        finally
        {
            File.Delete(script);
        }
    }

    internal static string BuildScript(string path) =>
        path.AsSpan().ContainsAny('"', '\r', '\n')
            ? throw new ArgumentException("Invalid disk path.", nameof(path))
            : $"select vdisk file=\"{path}\"\r\nattach vdisk readonly\r\ncompact vdisk noerr\r\ndetach vdisk\r\nexit\r\n";

    private static bool IsInUse(string path)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return false;
        }
        catch (IOException e) when (e is not (FileNotFoundException or DirectoryNotFoundException))
        {
            return true;
        }
    }
}
