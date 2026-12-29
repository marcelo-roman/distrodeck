using Distrodeck.Domain.Commands;

namespace Distrodeck.Application.Commands;

public sealed record TerminalStep(string Text, CommandTarget Target = CommandTarget.Linux, bool IsScript = false)
{
    public static TerminalStep Shell { get; } = new("");
}
