using System.Runtime.InteropServices;

namespace Distrodeck.Infrastructure.Machine;

// The only place that finds out whether the app runs from the package of the Microsoft Store.
internal static partial class PackageIdentity
{
    // The id in the manifest of the package.
    public const string StartupTaskId = "Distrodeck";

    private const int LongestName = 255;

    // The name of the folder of the package in AppData, or null outside a package.
    public static string? FamilyName { get; } = OperatingSystem.IsWindows() ? ReadFamilyName() : null;

    public static bool Exists => FamilyName is not null;

    private static string? ReadFamilyName()
    {
        var length = LongestName;
        var name = new char[length];
        return GetCurrentPackageFamilyName(ref length, name) == 0 ? new(name, 0, length - 1) : null; // the length counts the zero at the end
    }

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetCurrentPackageFamilyName(ref int length, [Out] char[] name);
}
