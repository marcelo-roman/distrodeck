using System.Text.Json.Serialization;

namespace Distrodeck.Application.Backups;

public sealed class BackupPlan
{
    public bool IsEnabled { get; set; }
    public List<string> Distributions { get; set; } = [];
    public string Folder { get; set; } = "";
    public int EveryDays { get; set; } = 7;
    public int Keep { get; set; } = 3;

    public Dictionary<string, DateTime> LastRuns { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Distribution { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? LastRunAt { get; set; }

    [JsonIgnore]
    public DateTime? NextRunAt => Distributions.Count == 0 ? null : Distributions.Min(NextRunOf);

    public IReadOnlyList<string> FindDue(DateTime now) => IsEnabled ? [.. Distributions.Where(d => now >= NextRunOf(d))] : [];

    public void Upgrade()
    {
        if (Distribution is { Length: > 0 } name && Distributions.Count == 0)
        {
            Distributions.Add(name);
            if (LastRunAt is { } lastRun) LastRuns[name] = lastRun;
        }

        (Distribution, LastRunAt) = (null, null);
    }

    private DateTime NextRunOf(string distribution) => LastRuns.TryGetValue(distribution, out var lastRun) ? lastRun.AddDays(EveryDays) : DateTime.MinValue;
}
