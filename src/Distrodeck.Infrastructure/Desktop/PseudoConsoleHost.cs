using System.Runtime.Versioning;
using Distrodeck.Application.Terminals;

namespace Distrodeck.Infrastructure.Desktop;

[SupportedOSPlatform("windows")]
internal sealed class PseudoConsoleHost : ITerminalHost
{
    public ITerminalProcess Start(IReadOnlyList<string> commandLine, TerminalSize size, Action<ReadOnlyMemory<byte>> onOutput, Action<int> onExit) =>
        new PseudoConsole(CommandLine.Join(commandLine), size, onOutput, onExit);
}
