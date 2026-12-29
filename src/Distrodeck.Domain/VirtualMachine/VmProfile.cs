namespace Distrodeck.Domain.VirtualMachine;

public sealed record VmProfile(string Name, int MemoryGigabytes, int Processors)
{
    public bool Matches(VmLimits limits) => limits.MemoryBytes == (long)MemoryGigabytes << 30 && limits.Processors == Processors;
}
