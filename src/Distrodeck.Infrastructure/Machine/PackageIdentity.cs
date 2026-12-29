using System.Runtime.InteropServices;

namespace Distrodeck.Infrastructure.Machine;

// The only place that finds out whether the app runs from the package of the Microsoft Store.
internal static partial class PackageIdentity
{
    // The id in the manifest of the package.
    public const string StartupTaskId = "Distrodeck";

    private const int NoPackage = 15700;

    public static bool Exists { get; } = OperatingSystem.IsWindows() && ReadName() != NoPackage;

    private static int ReadName()
    {
        var length = 0;
        return GetCurrentPackageFullName(ref length, 0);
    }

    [LibraryImport("kernel32.dll")]
    private static partial int GetCurrentPackageFullName(ref int length, nint name);
}
