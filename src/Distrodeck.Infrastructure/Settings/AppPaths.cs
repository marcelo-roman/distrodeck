using Distrodeck.Infrastructure.Machine;

namespace Distrodeck.Infrastructure.Settings;

internal static class AppPaths
{
    private static readonly string Home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    private static readonly string LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    // Where the installed app keeps its data.
    public static string ClassicData { get; } = FindData(isPackaged: false);

    public static string Data { get; } = FindData(PackageIdentity.Exists);
    public static string Distributions { get; } = FindDistributions(PackageIdentity.Exists);
    public static string Cache { get; } = FindCache(PackageIdentity.FamilyName);
    public static string WslConfig { get; } = Path.Combine(Home, ".wslconfig");

    // Windows deletes what a package writes in AppData when the package is uninstalled. It would take the password of the copies with it.
    internal static string FindData(bool isPackaged) => isPackaged
        ? Path.Combine(Home, ".distrodeck")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Distrodeck");

    // In AppData, a package would also see a folder that WSL does not.
    internal static string FindDistributions(bool isPackaged) =>
        Path.Combine(isPackaged ? Home : LocalAppData, "wsl");

    // WebView2 writes in the real AppData even inside a package, so the package names its own folder, which leaves with it.
    internal static string FindCache(string? packageFamily) => packageFamily is null
        ? Path.Combine(LocalAppData, "Distrodeck")
        : Path.Combine(LocalAppData, "Packages", packageFamily, "LocalCache");
}
