using Distrodeck.Application.Desktop;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class InstalledPrograms(ProgramFinder programs) : IInstalledPrograms
{
    public IReadOnlyList<TerminalApp> FindTerminals() => [.. Enum.GetValues<TerminalApp>().Where(t => programs.IsInstalled(TerminalProgram.Of(t)))];

    public IReadOnlyList<EditorApp> FindEditors() => [.. Enum.GetValues<EditorApp>().Where(e => programs.IsInstalled(EditorProgram.Of(e)))];
}
