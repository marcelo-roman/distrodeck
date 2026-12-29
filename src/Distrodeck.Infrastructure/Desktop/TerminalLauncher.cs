using Distrodeck.Application.Errors;
using Distrodeck.Application.Settings;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class TerminalLauncher(ProgramFinder programs, ISettingsStore settings)
{
    public void Open(string title, IEnumerable<string> command, string? profile = null)
    {
        var terminal = TerminalProgram.Of(settings.Current.Terminal);
        try
        {
            WindowsShell.Start(programs.FindTerminal(terminal), terminal.Run(title, profile, command));
        }
        catch (ProgramNotFoundException)
        {
            throw new ProgramNotFoundException(terminal.Name);
        }
    }
}
