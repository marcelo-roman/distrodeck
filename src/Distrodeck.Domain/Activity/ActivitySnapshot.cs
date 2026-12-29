using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Activity;

public sealed record RunningProcess(int Id, string Name, string User, long MemoryBytes, double Cores, string Directory, string CommandLine)
{
    public string DisplayName => ProgramName.Describe(Name);
}

public sealed record ContainerUsage(string Name, long MemoryBytes, double Cores, ContainerEngine Engine = ContainerEngine.Docker);

public sealed record ActivitySnapshot(IReadOnlyList<RunningProcess> Processes, IReadOnlyList<ContainerUsage> Containers);
