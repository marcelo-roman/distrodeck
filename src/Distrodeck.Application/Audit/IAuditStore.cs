using Distrodeck.Domain.Audit;

namespace Distrodeck.Application.Audit;

public interface IAuditStore
{
    IReadOnlyList<AuditEntry> Load();
    void Append(AuditEntry entry);
    void Replace(IReadOnlyList<AuditEntry> entries);
}
