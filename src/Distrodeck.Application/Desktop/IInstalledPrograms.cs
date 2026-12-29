namespace Distrodeck.Application.Desktop;

public enum TerminalApp { WindowsTerminal, WindowsTerminalWindow, WezTerm, Alacritty, ConsoleHost }

public enum EditorApp { VisualStudioCode, VisualStudioCodeInsiders, Cursor, Windsurf, VsCodium, Zed }

public interface IInstalledPrograms
{
    IReadOnlyList<TerminalApp> FindTerminals();
    IReadOnlyList<EditorApp> FindEditors();
}
