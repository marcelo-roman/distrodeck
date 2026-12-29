using Distrodeck.Application.Commands;
using Distrodeck.Domain.Commands;
using Distrodeck.Infrastructure.Wsl;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class LinuxCommandLauncher(WslCli cli, TerminalLauncher terminal) : ICommandLauncher
{
    public CommandTarget Target => CommandTarget.Linux;

    public async Task LaunchAsync(TerminalStep step, string title, string distribution)
    {
        await cli.RunScriptAsync(distribution, ShellScripts.InstallRunner);
        terminal.Open(title, ["wsl.exe", "-d", distribution, "--cd", "~", "--exec",
            "sh", "-c", $"exec ~/.local/bin/distrodeck-run {ShellScripts.ToBase64(step.Text)}"]);
    }

    public IReadOnlyList<string> BuildCommandLine(TerminalStep step, string distribution) =>
        ["wsl.exe", "-d", distribution, "--cd", "~", "--exec", .. ShellScripts.AsArguments(step.IsScript ? step.Text : ShellScripts.RunCommand(step.Text))];
}
