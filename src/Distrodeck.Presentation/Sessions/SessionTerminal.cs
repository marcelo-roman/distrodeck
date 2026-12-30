using Distrodeck.Application.Commands;
using Distrodeck.Application.Sessions;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.Presentation.Sessions;

public sealed class SessionTerminal(TerminalPanelViewModel panel, CommandService commands, CommandRunner runner, ISettingsStore settings) : ISessionTerminal
{
    public bool IsRunning(string distribution, string command)
    {
        var step = new TerminalStep(command);
        return panel.Sessions.Any(s => s.IsRunning && s.Distribution == distribution && s.Steps.SequenceEqual([step]));
    }

    public async Task<SessionTab?> StartAsync(string distribution, string title, string command)
    {
        var step = new TerminalStep(command);
        if (!settings.Current.RunsCommandsInside)
        {
            await commands.LaunchAsync(step, title, distribution);
            return null;
        }

        var tab = panel.Run(title, distribution, [step]);
        tab.Repeat = () => _ = runner.RunAsync(title, distribution, step, AuditAction.CommandRun, detail: command);
        return new(tab.Id, WaitForExitAsync(tab));
    }

    public bool IsRunning(string tabId) => Find(tabId) is { IsRunning: true };

    public void Stop(string tabId) => Find(tabId)?.Stop();

    private TerminalSession? Find(string tabId) => panel.Sessions.FirstOrDefault(s => s.Id == tabId);

    private static async Task<int> WaitForExitAsync(TerminalSession tab)
    {
        await tab.Completion;
        return tab.ExitCode;
    }
}
