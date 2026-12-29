using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Activity;

public sealed record RunningProcess(int Id, string Name, string User, long MemoryBytes, double Cores, string Directory, string CommandLine)
{
    public ProgramIdentity Program { get; } = ProgramIdentifier.Identify(Name, CommandLine);
}

public sealed record ContainerUsage(string Name, long MemoryBytes, double Cores, ContainerEngine Engine = ContainerEngine.Docker, string Image = "");

public sealed record ActivitySnapshot(IReadOnlyList<RunningProcess> Processes, IReadOnlyList<ContainerUsage> Containers);
