using System.Runtime.Versioning;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Terminals;
using Distrodeck.Infrastructure.Machine;
using Microsoft.Win32;

namespace Distrodeck.Infrastructure.Desktop;

[SupportedOSPlatform("windows")]
internal sealed class WindowsTerminalLooks(ProgramFinder programs) : ITerminalLooks
{
    private const string ThemeKey = @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly WindowsTerminalFiles _files = new(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        InstalledPackage.FindFolder,
        () => programs.FindTerminal(TerminalProgram.Of(TerminalApp.WindowsTerminal)));

    public TerminalLook Find(string distribution) => _files.Read(IsWindowsDark()).FindLook(distribution);

    private static bool IsWindowsDark() => Registry.GetValue(ThemeKey, "AppsUseLightTheme", 1) is 0;
}
