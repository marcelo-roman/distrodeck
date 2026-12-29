namespace Distrodeck.Domain.Workspaces;

public enum ContainerEngine { Docker, Podman, Wsl }

public static class ContainerEngines
{
    public static string Command(this ContainerEngine engine) => engine switch
    {
        ContainerEngine.Podman => "podman",
        ContainerEngine.Wsl => "wslc",
        _ => "docker",
    };
}

public sealed record Container(string Name, string State, string Status, string Image, ContainerEngine Engine = ContainerEngine.Docker)
{
    public bool IsRunning => State == "running";
}
