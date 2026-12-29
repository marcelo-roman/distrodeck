namespace Distrodeck.Domain.VirtualMachine;

public sealed record VmOptions(string? NetworkingMode, string? MemoryReclaim, bool KeepsRunning)
{
    public const string MirroredNetwork = "mirrored", NoNetwork = "none";
    public const string GradualReclaim = "gradual", NoReclaim = "disabled";
}
