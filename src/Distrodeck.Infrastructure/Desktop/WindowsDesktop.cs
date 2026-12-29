using Distrodeck.Application.Desktop;
using Distrodeck.Application.Settings;
using Distrodeck.Infrastructure.Settings;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class WindowsDesktop(ProgramFinder programs, TerminalLauncher terminal, ISettingsStore settings) : IDesktop
{
    public void OpenTerminal(string distribution, string? directory = null, string? title = null) =>
        terminal.Open(title ?? distribution, ["wsl.exe", "-d", distribution, "--cd", directory ?? "~"], profile: distribution);

    public void OpenEditor(string distribution, string directory)
    {
        var editor = EditorProgram.Of(settings.Current.Editor);
        WindowsShell.Start(programs.FindEditor(editor), editor.OpenFolder(distribution, directory));
    }

    public void OpenFolder(string distribution, string directory) =>
        WindowsShell.Start("explorer.exe", $@"\\wsl.localhost\{distribution}{directory.Replace('/', '\\')}");

    public void EditVmConfiguration() => WindowsShell.Start("notepad.exe", AppPaths.WslConfig);

    public void OpenUrl(string url) => WindowsShell.Start(url);

    public void OpenDataFolder() => WindowsShell.Start(AppPaths.Data);
}
