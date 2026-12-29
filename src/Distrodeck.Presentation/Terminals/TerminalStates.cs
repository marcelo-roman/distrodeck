using Distrodeck.Domain.Audit;

namespace Distrodeck.Presentation.Terminals;

public static class TerminalStates
{
    public static AuditOutcome ToOutcome(this TerminalState state) => state switch
    {
        TerminalState.Succeeded => AuditOutcome.Succeeded,
        TerminalState.Stopped => AuditOutcome.Stopped,
        _ => AuditOutcome.Failed,
    };
}
