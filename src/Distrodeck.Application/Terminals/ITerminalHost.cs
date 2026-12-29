namespace Distrodeck.Application.Terminals;

public readonly record struct TerminalSize(int Columns, int Rows)
{
    public static TerminalSize Default { get; } = new(120, 30);
}

public interface ITerminalHost
{
    ITerminalProcess Start(IReadOnlyList<string> commandLine, TerminalSize size, Action<ReadOnlyMemory<byte>> onOutput, Action<int> onExit);
}
