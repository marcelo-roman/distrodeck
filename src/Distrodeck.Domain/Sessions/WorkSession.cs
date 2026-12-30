using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Sessions;

// What the user chose for the session of a repository, in the order it starts.
public sealed record WorkSession(IReadOnlyList<ContainerReference> Containers, IReadOnlyList<string> Commands, bool OpensEditor)
{
    public static IReadOnlyList<string> ReadCommands(string text) =>
        text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public bool HasSteps() => Containers.Count > 0 || Commands.Count > 0 || OpensEditor;
}
