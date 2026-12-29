namespace Distrodeck.Domain.Commands;

public enum CommandTarget { Linux, Windows, Root }

public sealed record SavedCommand(
    string Name, string Text, string Description = "", string Group = "", CommandTarget Target = CommandTarget.Linux, bool IsFavorite = false)
{
    public bool ShutsDownWsl => Text.Trim().Equals("wsl --shutdown", StringComparison.OrdinalIgnoreCase);
}
