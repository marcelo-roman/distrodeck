using System.Globalization;
using System.Text.RegularExpressions;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Maintenance;

namespace Distrodeck.Infrastructure.Wsl;

internal static partial class ActivityParser
{
    public static IReadOnlyList<RunningProcess> Processes(string output) =>
        [.. Rows(output, 7).Select(p => new RunningProcess(int.Parse(p[0], CultureInfo.InvariantCulture), p[1], p[2], Number(p[3]), Number(p[4]) / 1000d, p[5], p[6].Trim()))];

    public static DistributionLoad Load(string output) =>
        Rows(output, 2).Select(p => new DistributionLoad(Number(p[0]), Number(p[1]) / 1000d)).FirstOrDefault();

    public static PortsSnapshot Ports(string output)
    {
        var containers = ContainersByPort(output);
        IReadOnlyList<ListeningPort> ports = [.. Rows(output, 6).Where(p => !p[0].StartsWith('@'))
            .Select(p => ReadPort(p, containers))
            .DistinctBy(p => (p.Number, p.ProcessId ?? 0, p.Container)).DistinctBy(p => (p.Number, p.Program))
            .OrderBy(p => p.Number)];
        return new(ports, OutputParser.Lines(output).FirstOrDefault(l => l.StartsWith('='))?[1..] ?? "");
    }

    private static Dictionary<int, string> ContainersByPort(string output) => OutputParser.Lines(output)
        .Where(l => l.StartsWith('@')).Select(l => l[1..].Split('\t', 2)).Where(p => p.Length == 2)
        .SelectMany(p => PublishedPort().Matches(p[1]).Select(m => (Port: (int)Number(m.Groups[1].Value), Container: p[0])))
        .DistinctBy(p => p.Port)
        .ToDictionary(p => p.Port, p => p.Container);

    private static ListeningPort ReadPort(string[] fields, Dictionary<int, string> containers)
    {
        var number = (int)Number(fields[0]);
        int? processId = fields[2].Length > 0 ? (int)Number(fields[2]) : null;
        return new(number, fields[1].Trim('[', ']'), processId, fields[3], fields[4], fields[5], containers.GetValueOrDefault(number));
    }

    public static CleanupReport Cleanup(string output)
    {
        var rows = Rows(output, 2).ToLookup(p => p[0], p => Size(p[1].Split('(')[0]));
        return new([.. rows.Where(r => r.Key != "used").Select(r => new CleanupItem(r.Key, r.Sum())).OrderByDescending(i => i.Bytes)], rows["used"].Sum());
    }

    public static IReadOnlyDictionary<string, string> Facts(string output) =>
        OutputParser.Lines(output).Select(l => l.Split('=', 2)).Where(p => p.Length == 2).DistinctBy(p => p[0]).ToDictionary(p => p[0], p => p[1]);

    public static long Size(string text)
    {
        var match = SizeText().Match(text);
        if (!match.Success) return 0;
        var step = match.Groups[3].Success ? 1024d : 1000d;
        var power = match.Groups[2].Value.ToUpperInvariant() switch { "K" => 1, "M" => 2, "G" => 3, "T" => 4, _ => 0 };
        return (long)(Decimal(match.Groups[1].Value) * Math.Pow(step, power));
    }

    public static double Percentage(string text) => Decimal(text.Trim().TrimEnd('%')) / 100;

    private static IEnumerable<string[]> Rows(string output, int columns) =>
        OutputParser.Lines(output).Select(l => l.Split('\t', columns)).Where(p => p.Length == columns);

    private static long Number(string text) => long.TryParse(text, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private static double Decimal(string text) => double.TryParse(text, CultureInfo.InvariantCulture, out var value) ? value : 0;

    [GeneratedRegex(@":(\d+)->")]
    private static partial Regex PublishedPort();

    [GeneratedRegex(@"^\s*([\d.]+)\s*([kKMGT])?(i)?B?\s*$")]
    private static partial Regex SizeText();
}
