using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.VirtualMachine;

public interface IVmConfiguration
{
    VmLimits ReadLimits();
    VmOptions ReadOptions();
    void Apply(VmProfile profile);
    void Apply(VmOptions options);
}
