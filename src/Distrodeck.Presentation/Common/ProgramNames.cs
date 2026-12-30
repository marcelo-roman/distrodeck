using Distrodeck.Application.Desktop;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Common;

public static class ProgramNames
{
    public static string Describe(TerminalApp terminal) => terminal switch
    {
        TerminalApp.WindowsTerminal => Strings.WindowsTerminalTab,
        TerminalApp.WindowsTerminalWindow => Strings.WindowsTerminalWindow,
        TerminalApp.ConsoleHost => Strings.WindowsConsole,
        _ => $"{terminal}",
    };

    public static string Describe(EditorApp editor) => editor switch
    {
        EditorApp.VisualStudioCode => "VS Code",
        EditorApp.VisualStudioCodeInsiders => "VS Code Insiders",
        EditorApp.VsCodium => "VSCodium",
        _ => $"{editor}",
    };

    // Docker goes without a name.
    public static string? Describe(ContainerEngine engine) => engine switch
    {
        ContainerEngine.Docker => null,
        ContainerEngine.Wsl => "WSL",
        _ => $"{engine}",
    };
}
