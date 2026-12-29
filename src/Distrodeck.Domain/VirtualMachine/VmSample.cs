namespace Distrodeck.Domain.VirtualMachine;

public readonly record struct VmSample(bool IsRunning, double Cores, long MemoryBytes, DateTime StartedAt, long ContainerMemoryBytes = 0)
{
    public static VmSample Off { get; } = new(false, 0, 0, default);
}
