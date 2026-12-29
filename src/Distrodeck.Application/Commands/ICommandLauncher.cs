using Distrodeck.Domain.Commands;

namespace Distrodeck.Application.Commands;

public interface ICommandLauncher
{
    CommandTarget Target { get; }

    Task LaunchAsync(TerminalStep step, string title, string distribution);

    IReadOnlyList<string> BuildCommandLine(TerminalStep step, string distribution);
}
