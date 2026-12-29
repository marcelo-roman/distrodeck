using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Activity;

namespace Distrodeck.Application.Activity;

public sealed class DistributionMonitor(IActivityGateway activity, TimeProvider clock)
{
    private static readonly TimeSpan MaximumGap = VmWatcher.Interval * 4;

    private readonly Dictionary<string, Track> _tracks = [];

    public IReadOnlyList<DistributionLoad> HistoryOf(string distribution) => FindTrack(distribution)?.Loads ?? [];

    public async Task MeasureAsync(string distribution)
    {
        var load = await activity.MeasureAsync(distribution);
        var track = FindTrack(distribution) ?? (_tracks[distribution] = new());
        track.Loads.Add(load);
        if (track.Loads.Count > VmWatcher.HistoryLength) track.Loads.RemoveAt(0);
        track.MeasuredAt = clock.GetUtcNow();
    }

    private Track? FindTrack(string distribution) =>
        _tracks.GetValueOrDefault(distribution) is { } track && clock.GetUtcNow() - track.MeasuredAt <= MaximumGap ? track : null;

    private sealed class Track
    {
        public List<DistributionLoad> Loads { get; } = [];
        public DateTimeOffset MeasuredAt { get; set; }
    }
}
