namespace Distrodeck.Application.Snapshots;

public sealed class SnapshotPlan
{
    public bool IsEnabled { get; set; }
    public string Distribution { get; set; } = "";
    public string Folder { get; set; } = "";
    public int EveryDays { get; set; } = 1;
    public DateTime? LastRunAt { get; set; }
    public DateTime? LastCheckAt { get; set; }

    public bool IsDue(DateTime now) => IsEnabled && Folder.Length > 0 && (LastRunAt is null || now - LastRunAt >= TimeSpan.FromDays(EveryDays));
}
