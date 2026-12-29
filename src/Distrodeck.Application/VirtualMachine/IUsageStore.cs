using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.VirtualMachine;

public interface IUsageStore
{
    IReadOnlyList<DailyUsage> Load();
    void Save(IReadOnlyList<DailyUsage> days);
}
