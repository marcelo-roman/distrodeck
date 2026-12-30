using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Sessions;

// Received: another session started it, closed first and left this one to stop it.
public enum ContainerOrigin { AlreadyOn, Started, Received }

// The StartId has the id of the container and the time of the start. It is empty when the engine did not say it, and null when the container was not seen running.
public sealed record SessionContainer(ContainerReference Container, string? StartId, ContainerOrigin Origin)
{
    private string? ContainerId => StartId?.Split(' ')[0];

    public bool HasSameId(SessionContainer other) => ContainerId is { Length: > 0 } id && id == other.ContainerId;
}

// Without a tab, the command opened in a terminal outside the app.
public sealed record SessionCommand(string Text, string? TabId);

public sealed record OpenSession(DateTimeOffset LastStartAt)
{
    public IReadOnlyList<SessionContainer> Containers { get; init; } = [];
    public IReadOnlyList<SessionCommand> Commands { get; init; } = [];
    public bool IsComplete { get; init; }

    public IReadOnlyList<SessionContainer> ListContainersToStop() => [.. Containers.Where(c => c.Origin is not ContainerOrigin.AlreadyOn)];

    public OpenSession With(SessionContainer container) => this with { Containers = [.. Containers.Where(c => c.Container != container.Container), container] };

    public OpenSession With(SessionCommand command) => this with { Commands = [.. Commands, command] };

    public OpenSession Without(SessionContainer container) => this with { Containers = [.. Containers.Where(c => c != container)] };

    public OpenSession Without(SessionCommand command) => this with { Commands = [.. Commands.Where(c => c != command)] };

    // Two distributions may have different containers with the same name, but not with the same id.
    public bool Uses(SessionContainer container, bool isSameDistribution) =>
        Containers.Any(c => c.Container == container.Container && (isSameDistribution || c.HasSameId(container)));

    public OpenSession Receive(SessionContainer container) =>
        Containers.Contains(container with { Origin = ContainerOrigin.Started }) ? this : With(container with { Origin = ContainerOrigin.Received });

    // Nothing that a session has to stop survives the virtual machine. The containers of WSL have another one.
    public bool HasEnded(VmSample vm)
    {
        if (vm.ContainerMemoryBytes > 0 && ListContainersToStop().Any(c => c.Container.Engine is ContainerEngine.Wsl)) return false;
        return !vm.IsRunning || LastStartAt.UtcDateTime < vm.StartedAt.ToUniversalTime();
    }
}
