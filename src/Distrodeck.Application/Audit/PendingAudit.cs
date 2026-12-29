using Distrodeck.Domain.Audit;

namespace Distrodeck.Application.Audit;

public sealed class PendingAudit(Action<AuditOutcome, string> record)
{
    private int _hasEnded;

    public void End(AuditOutcome outcome, string error = "")
    {
        if (Interlocked.Exchange(ref _hasEnded, 1) == 0) record(outcome, error);
    }
}
