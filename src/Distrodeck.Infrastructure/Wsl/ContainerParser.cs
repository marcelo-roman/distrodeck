using System.Text.Json;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Infrastructure.Settings;

namespace Distrodeck.Infrastructure.Wsl;

internal static class ContainerParser
{
    public static IReadOnlyList<Container> Containers(string output) => Sort(
        from line in OutputParser.Lines(output)
        let fields = line.Split('|', 5)
        where fields.Length == 5 && Enum.IsDefined(typeof(ContainerEngine), fields[0])
        select new Container(fields[1], fields[2], fields[3], fields[4], Enum.Parse<ContainerEngine>(fields[0])));

    public static IReadOnlyList<Container> WslContainers(string output) => Sort(
        OutputParser.Lines(output.Replace("\0", "")).Select(ReadWslContainer).OfType<WslcRow>()
            .Where(r => r.Names.Length > 0)
            .Select(r => new Container(r.Names, r.State, r.Status, r.Image, ContainerEngine.Wsl)));

    // Empty when the answer does not have it.
    public static string WslStart(string output)
    {
        var text = output.Replace("\0", "").Trim();
        try
        {
            var details = JsonSerializer.Deserialize<WslcDetails[]>(text.StartsWith('{') ? $"[{text}]" : text, JsonFile.Options);
            return details is [{ Id.Length: > 0, State.StartedAt.Length: > 0 } container, ..] ? $"{container.Id} {container.State.StartedAt}" : "";
        }
        catch (JsonException)
        {
            return "";
        }
    }

    public static IReadOnlyList<ContainerUsage> Usage(string output) =>
    [
        .. from line in OutputParser.Lines(output)
           where line.StartsWith('#')
           let fields = line[1..].Split('\t')
           where fields.Length >= 4 && Enum.IsDefined(typeof(ContainerEngine), fields[0])
           select new ContainerUsage(fields[1], ActivityParser.Size(fields[2].Split('/')[0]), ActivityParser.Percentage(fields[3]), Enum.Parse<ContainerEngine>(fields[0]), fields.ElementAtOrDefault(4) ?? ""),
    ];

    private static IReadOnlyList<Container> Sort(IEnumerable<Container> containers) =>
        [.. containers.OrderByDescending(c => c.IsRunning).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)];

    private static WslcRow? ReadWslContainer(string line)
    {
        try
        {
            return line.TrimStart().StartsWith('{') ? JsonSerializer.Deserialize<WslcRow>(line, JsonFile.Options) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record WslcDetails(string Id = "", WslcState? State = null);

    private sealed record WslcState(string StartedAt = "");

    private sealed record WslcRow(string Names = "", string State = "", string Status = "", string Image = "");
}
