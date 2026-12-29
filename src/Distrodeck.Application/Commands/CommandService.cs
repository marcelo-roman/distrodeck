using Distrodeck.Application.Settings;
using Distrodeck.Domain.Commands;

namespace Distrodeck.Application.Commands;

public sealed class CommandService(IEnumerable<ICommandLauncher> launchers, ISettingsStore settings)
{
    private readonly Dictionary<CommandTarget, ICommandLauncher> _launchers = launchers.ToDictionary(l => l.Target);

    public IReadOnlyList<SavedCommand> Commands => settings.Current.Commands;

    public Task LaunchAsync(TerminalStep step, string title, string distribution) => _launchers[step.Target].LaunchAsync(step, title, distribution);

    public IReadOnlyList<string> BuildCommandLine(TerminalStep step, string distribution) => _launchers[step.Target].BuildCommandLine(step, distribution);

    public void Save(SavedCommand command, SavedCommand? previous = null)
    {
        var commands = settings.Current.Commands;
        var index = previous is null ? -1 : commands.IndexOf(previous);
        if (index >= 0) commands[index] = command;
        else commands.Add(command);
        settings.Save();
    }

    public void Remove(SavedCommand command)
    {
        settings.Current.Commands.Remove(command);
        settings.Save();
    }
}
