using Distrodeck.Application.Desktop;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed record EditorProgram(EditorApp App, string Name, string Folder, string File, string Launcher)
{
    private static readonly EditorProgram[] All =
    [
        new(EditorApp.VisualStudioCode, "Visual Studio Code", "Microsoft VS Code", "Code.exe", "code.cmd"),
        new(EditorApp.VisualStudioCodeInsiders, "Visual Studio Code Insiders", "Microsoft VS Code Insiders", "Code - Insiders.exe", "code-insiders.cmd"),
        new(EditorApp.Cursor, "Cursor", "cursor", "Cursor.exe", "cursor.cmd"),
        new(EditorApp.Windsurf, "Windsurf", "Windsurf", "Windsurf.exe", "windsurf.cmd"),
        new(EditorApp.VsCodium, "VSCodium", "VSCodium", "VSCodium.exe", "codium.cmd"),
        new(EditorApp.Zed, "Zed", Path.Combine("Zed", "bin"), "zed.exe", "zed.exe"),
    ];

    public static EditorProgram Of(EditorApp app) => All.First(e => e.App == app);

    public string[] OpenFolder(string distribution, string directory) =>
        App == EditorApp.Zed ? ["--wsl", distribution, directory] : ["--remote", $"wsl+{distribution}", directory];
}
