using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.VirtualMachine;

public interface IVmMonitor
{
    VmSample Sample();
}
