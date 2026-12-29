using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Activity;

public sealed class ProjectOwners(IReadOnlyList<Project> projects, string projectsDirectory)
{
    private readonly Dictionary<string, Project> _byFolder = projects.DistinctBy(p => p.Path).ToDictionary(p => $"{projectsDirectory}/{p.Path}");

    // The deepest project that contains the folder.
    public Project? Find(string directory)
    {
        for (var folder = directory; folder.Length > projectsDirectory.Length; folder = folder[..folder.LastIndexOf('/')])
        {
            if (_byFolder.TryGetValue(folder, out var project)) return project;
            if (!folder.Contains('/')) return null;
        }

        return null;
    }
}
