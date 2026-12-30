namespace Distrodeck.Domain.Workspaces;

public sealed record ContainerReference(string Name, ContainerEngine Engine = ContainerEngine.Docker);
