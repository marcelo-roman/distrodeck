using System.Runtime.InteropServices;

namespace Distrodeck.Infrastructure.Machine;

internal static partial class InstalledPackage
{
    private const int BufferIsTooSmall = 122;
    private const int LongestPath = 1024;

    public static string? FindFolder(string family)
    {
        if (!OperatingSystem.IsWindows()) return null;
        var (count, length) = (0, 0);
        if (GetPackagesByPackageFamily(family, ref count, null, ref length, null) != BufferIsTooSmall) return null;
        var names = new char[length];
        if (GetPackagesByPackageFamily(family, ref count, new nint[count], ref length, names) != 0) return null;

        var pathLength = LongestPath;
        var path = new char[pathLength];
        return GetPackagePathByFullName(ReadFirst(names), ref pathLength, path) == 0 ? ReadFirst(path) : null;
    }

    private static string ReadFirst(char[] text) => new(text, 0, Array.IndexOf(text, '\0'));

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetPackagesByPackageFamily(string family, ref int count, [Out] nint[]? fullNames, ref int length, [Out] char[]? buffer);

    [LibraryImport("kernel32.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int GetPackagePathByFullName(string fullName, ref int length, [Out] char[] path);
}
