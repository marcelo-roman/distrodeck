using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Activity;

public sealed record ProjectUsage(Project Project, int ProcessCount, long MemoryBytes, double Cores)
{
    public static IReadOnlyList<ProjectUsage> Summarize(IEnumerable<RunningProcess> processes, IReadOnlyList<Project> projects, string projectsDirectory)
    {
        var byDepth = projects.OrderByDescending(p => p.Path.Length).Select(p => (Project: p, Folder: $"{projectsDirectory}/{p.Path}")).ToList();
        return [.. processes
            .Select(p => (Process: p, Owner: byDepth.Find(x => p.Directory == x.Folder || p.Directory.StartsWith(x.Folder + "/", StringComparison.Ordinal)).Project))
            .Where(x => x.Owner is not null)
            .GroupBy(x => x.Owner.Path)
            .Select(g => new ProjectUsage(g.First().Owner, g.Count(), g.Sum(x => x.Process.MemoryBytes), g.Sum(x => x.Process.Cores)))
            .OrderByDescending(u => u.MemoryBytes)];
    }
}
