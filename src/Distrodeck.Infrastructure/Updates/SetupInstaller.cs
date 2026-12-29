using System.Diagnostics;
using System.Security.Cryptography;
using Distrodeck.Application.Updates;

namespace Distrodeck.Infrastructure.Updates;

internal sealed class SetupInstaller(string programFolder) : IAppInstaller
{
    private static readonly TimeSpan DownloadTimeout = TimeSpan.FromMinutes(15);

    public bool CanInstall => File.Exists(Path.Combine(programFolder, "unins000.exe"));

    public async Task<string> DownloadAsync(AppRelease release)
    {
        if (release is not { SetupAddress: { } address, SetupHash: { } hash }) throw new ArgumentException("This version has no installer.", nameof(release));
        var path = Path.Combine(Directory.CreateTempSubdirectory("Distrodeck-").FullName, $"Distrodeck-{release.Version}-setup.exe");
        using var client = WebClient.Create(DownloadTimeout);
        await using (var file = File.Create(path))
        await using (var content = await client.GetStreamAsync(address)) await content.CopyToAsync(file);
        await CheckAsync(path, hash);
        return path;
    }

    public void Run(string setup) => Process.Start(new ProcessStartInfo(setup, ["/SILENT", "/RELAUNCH=1"]) { UseShellExecute = false })?.Dispose();

    internal static async Task CheckAsync(string path, string hash)
    {
        await using (var file = File.OpenRead(path))
        {
            if (Convert.ToHexString(await SHA256.HashDataAsync(file)).Equals(hash, StringComparison.OrdinalIgnoreCase)) return;
        }

        File.Delete(path);
        throw new InvalidDataException("The hash of the installer does not match the published one.");
    }
}
