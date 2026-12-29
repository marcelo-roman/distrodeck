using Distrodeck.Application.Errors;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class ProgramFinder(Func<string> readSearchPath, IReadOnlyList<string> programFolders, Func<string, bool> exists)
{
    public static ProgramFinder ForThisComputer() => new(
        () => Environment.GetEnvironmentVariable("PATH") ?? "",
        [
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
        ],
        File.Exists);

    public string FindPowerShell() => SearchFolders.Any(folder => exists(Path.Combine(folder, "pwsh.exe"))) ? "pwsh.exe" : "powershell.exe";

    public string FindEditor(EditorProgram editor) => EditorCandidates(editor).FirstOrDefault(exists) ?? throw new ProgramNotFoundException(editor.Name);

    public string FindTerminal(TerminalProgram terminal) => TerminalCandidates(terminal).FirstOrDefault(exists) ?? terminal.File;

    public bool IsInstalled(EditorProgram editor) => EditorCandidates(editor).Any(exists);

    public bool IsInstalled(TerminalProgram terminal) => TerminalCandidates(terminal).Any(exists);

    private string[] SearchFolders => readSearchPath().Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private IEnumerable<string> TerminalCandidates(TerminalProgram terminal) =>
        InProgramFolders(terminal.Folder, terminal.File).Concat(SearchFolders.Select(folder => Path.Combine(folder, terminal.File)));

    private IEnumerable<string> EditorCandidates(EditorProgram editor) => InProgramFolders(editor.Folder, editor.File)
        .Concat(SearchFolders.Where(folder => exists(Path.Combine(folder, editor.Launcher)))
            .SelectMany(folder => new[] { "", "..", Path.Combine("..", "..", "..") }.Select(above => Path.Combine(folder, above, editor.File))));

    private IEnumerable<string> InProgramFolders(string folder, string file) =>
        folder.Length == 0 ? [] : programFolders.Select(programs => Path.Combine(programs, folder, file));
}
