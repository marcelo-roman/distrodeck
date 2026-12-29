using Distrodeck.Application.Audit;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Terminals;

namespace Distrodeck.Presentation.Commands;

public sealed class CommandRunner(CommandService commands, DistributionSession session, TerminalPanelViewModel panel, AuditTrail audit, ISettingsStore settings, Notifier notifier)
{
    public async Task RunAsync(SavedCommand command)
    {
        if (command.ShutsDownWsl)
        {
            await session.ShutdownWslAsync();
            return;
        }

        if (RequestDistribution(command.Target) is not { } distribution) return;
        await RunAsync(command.Name, distribution, new(command.Text, command.Target), AuditAction.CommandRun, detail: command.Text);
    }

    public async Task FollowAsync(string title, string text, CommandTarget target)
    {
        if (RequestDistribution(target) is not { } distribution) return;
        if (settings.Current.RunsCommandsInside) panel.ShowLog(title, distribution, text, target);
        else await OpenAsync(title, distribution, new(text, target));
    }

    public Task FollowLogsAsync(ContainerEngine engine, string container) => FollowAsync(
        Strings.LogsTitle.With(container), $"{engine.Command()} logs --tail 200 -f {container}", engine is ContainerEngine.Wsl ? CommandTarget.Windows : CommandTarget.Linux);

    public async Task RunAsync(string title, string distribution, TerminalStep step, AuditAction action, string? target = null, string detail = "")
    {
        var pending = audit.Begin(action, target ?? title, detail);
        if (settings.Current.RunsCommandsInside)
        {
            var tab = panel.Run(title, distribution, [step]);
            tab.Repeat = () => _ = RunAsync(title, distribution, step, action, target, detail);
            _ = RecordAsync(tab, pending);
            return;
        }

        if (await OpenAsync(title, distribution, step)) pending.End(AuditOutcome.Opened);
        else pending.End(AuditOutcome.Failed, notifier.Current?.Text ?? "");
    }

    internal static async Task RecordAsync(TerminalSession tab, PendingAudit pending)
    {
        var state = await tab.Completion;
        pending.End(state.ToOutcome(), state is TerminalState.Failed ? tab.StateText : "");
    }

    private string? RequestDistribution(CommandTarget target) => target is CommandTarget.Windows ? session.SelectedName ?? "" : session.RequestSelected();

    private Task<bool> OpenAsync(string title, string distribution, TerminalStep step) =>
        notifier.RunAsync(() => commands.LaunchAsync(step, title, distribution), Strings.OpeningTerminal, Strings.OpenedInTerminal.With(title));
}
