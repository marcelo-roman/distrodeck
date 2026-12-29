using System.Text;
using Distrodeck.Application.Commands;
using Distrodeck.Domain.Commands;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed class WindowsCommandLauncher(ProgramFinder programs, TerminalLauncher terminal) : ICommandLauncher
{
    public CommandTarget Target => CommandTarget.Windows;

    public Task LaunchAsync(TerminalStep step, string title, string distribution)
    {
        terminal.Open(title, [programs.FindPowerShell(), "-NoLogo", "-NoExit", "-EncodedCommand", Encode(step.Text)]);
        return Task.CompletedTask;
    }

    // PowerShell only returns the exit code of the last program when asked to.
    public IReadOnlyList<string> BuildCommandLine(TerminalStep step, string distribution) =>
        [programs.FindPowerShell(), "-NoLogo", "-NoProfile", "-EncodedCommand",
            Encode($"Write-Host '> {step.Text.Replace("'", "''")}' -ForegroundColor DarkGray\n{step.Text}\nexit $LASTEXITCODE")];

    private static string Encode(string script) => Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
}
