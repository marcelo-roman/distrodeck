using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Activity;

public sealed record ProgramUsage(ProgramIdentity Program, Project? Project, IReadOnlyList<RunningProcess> Processes)
{
    public long MemoryBytes => Processes.Sum(p => p.MemoryBytes);
    public double Cores => Processes.Sum(p => p.Cores);

    // The same program in the same project is one line: a test runner alone opens a dozen processes.
    public static IReadOnlyList<ProgramUsage> Group(IEnumerable<RunningProcess> processes, ProjectOwners owners) =>
        [.. processes.Select(p => (Process: p, Owner: owners.Find(p.Directory)))
            .GroupBy(x => (x.Process.Program, x.Owner?.Path))
            .Select(g => new ProgramUsage(g.Key.Program, g.First().Owner, [.. g.Select(x => x.Process).OrderByDescending(p => p.MemoryBytes)]))];

    public static IReadOnlyList<ProgramUsage> List(IEnumerable<RunningProcess> processes, ProjectOwners owners) =>
        [.. processes.Select(p => new ProgramUsage(p.Program, owners.Find(p.Directory), [p]))];
}
