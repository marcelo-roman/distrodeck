using Distrodeck.Application.Commands;
using Distrodeck.Domain.Commands;
using Distrodeck.Infrastructure.Wsl;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class RootCommandLauncher(TerminalLauncher terminal) : ICommandLauncher
{
    private const string WaitForEnter = "\necho; echo Enter; read -r _";

    public CommandTarget Target => CommandTarget.Root;

    public Task LaunchAsync(TerminalStep step, string title, string distribution)
    {
        terminal.Open(title, Build(step.Text + WaitForEnter, distribution));
        return Task.CompletedTask;
    }

    public IReadOnlyList<string> BuildCommandLine(TerminalStep step, string distribution) =>
        Build(step.IsScript ? step.Text : ShellScripts.RunCommand(step.Text), distribution);

    private static string[] Build(string script, string distribution) =>
        ["wsl.exe", "-d", distribution, "-u", "root", "--cd", "/", "--exec", .. ShellScripts.AsArguments(script)];
}
