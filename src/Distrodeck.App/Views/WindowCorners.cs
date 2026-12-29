using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Distrodeck.App.Views;

internal static partial class WindowCorners
{
    private const int CornerPreferenceAttribute = 33;
    private const int RoundCorners = 2;

    public static void Round(Window window)
    {
        var preference = RoundCorners;
        _ = DwmSetWindowAttribute(new WindowInteropHelper(window).Handle, CornerPreferenceAttribute, ref preference, sizeof(int));
    }

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);
}
