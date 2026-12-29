using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Activity;

public sealed record ProjectUsage(Project Project, IReadOnlyList<RunningProcess> Processes)
{
    public long MemoryBytes => Processes.Sum(p => p.MemoryBytes);
    public double Cores => Processes.Sum(p => p.Cores);

    public static IReadOnlyList<ProjectUsage> Summarize(IEnumerable<RunningProcess> processes, ProjectOwners owners) =>
        [.. processes
            .Select(p => (Process: p, Owner: owners.Find(p.Directory)))
            .Where(x => x.Owner is not null)
            .GroupBy(x => x.Owner!.Path)
            .Select(g => new ProjectUsage(g.First().Owner!, [.. g.Select(x => x.Process)]))
            .OrderByDescending(u => u.MemoryBytes)];
}
