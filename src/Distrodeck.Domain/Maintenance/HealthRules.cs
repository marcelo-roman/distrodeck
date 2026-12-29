using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Domain.Maintenance;

public enum HealthTopic { Dns, Clock, Services, Interop, Docker, FileWatchers, DiskInside, DiskOnWindows, WindowsFolders, MemoryLimit }

public sealed record HealthFinding(HealthTopic Topic, bool IsHealthy, string Detail = "")
{
    public bool CanRepair => !IsHealthy && Topic is (HealthTopic.Clock or HealthTopic.Interop or HealthTopic.Docker or HealthTopic.FileWatchers);
}

public static class HealthRules
{
    private const long MinimumFreeBytes = 20L << 30;
    private const int MinimumFileWatchers = 200_000;
    private const int MaximumDiskPercent = 85;
    private static readonly TimeSpan ClockTolerance = TimeSpan.FromSeconds(10);

    public static IReadOnlyList<HealthFinding> Evaluate(IReadOnlyDictionary<string, string> facts, DateTimeOffset now, long freeBytesOnWindows, VmLimits limits)
    {
        string Fact(string name) => facts.GetValueOrDefault(name, "").Trim();
        long Number(string name) => long.TryParse(Fact(name), out var value) ? value : 0;

        var clockError = TimeSpan.FromSeconds(Math.Abs(now.ToUnixTimeSeconds() - Number("epoch")));
        List<HealthFinding> findings =
        [
            new(HealthTopic.Dns, Fact("dns") == "ok"),
            new(HealthTopic.Clock, clockError <= ClockTolerance, $"{clockError.TotalSeconds:0} s"),
            new(HealthTopic.Interop, Fact("interop") == "on"),
            new(HealthTopic.FileWatchers, Number("watches") >= MinimumFileWatchers, Fact("watches")),
            new(HealthTopic.DiskInside, Number("disk") <= MaximumDiskPercent, $"{Number("disk")}%"),
            new(HealthTopic.DiskOnWindows, freeBytesOnWindows >= MinimumFreeBytes, $"{freeBytesOnWindows >> 30} GB"),
            new(HealthTopic.WindowsFolders, Fact("mnt").Length == 0, Fact("mnt")),
            new(HealthTopic.MemoryLimit, limits.MemoryBytes is not null, limits.MemoryBytes is { } bytes ? $"{bytes >> 30} GB" : ""),
        ];
        if (Fact("systemd") == "on") findings.Add(new(HealthTopic.Services, Fact("failed").Length == 0, Fact("failed")));
        if (Fact("docker") != "none") findings.Add(new(HealthTopic.Docker, Fact("docker") == "ok"));
        return findings;
    }
}
