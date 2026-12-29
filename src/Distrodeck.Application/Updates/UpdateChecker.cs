using Distrodeck.Application.Product;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;

namespace Distrodeck.Application.Updates;

public sealed class UpdateChecker(IReleaseFeed feed, ISettingsStore settings, AppEdition edition, TimeProvider clock) : IBackgroundJob
{
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    private DateTimeOffset? _checkedAt;

    public static Version CurrentVersion { get; } = Simplify(typeof(UpdateChecker).Assembly.GetName().Version ?? new());

    public Version? Latest { get; private set; }

    public AppRelease? Available { get; private set; }

    public event EventHandler<Version>? Found;

    public async Task OnSampledAsync()
    {
        var now = clock.GetUtcNow();
        if (!settings.Current.NotifyNewVersion || now - _checkedAt < Interval) return;
        await CheckAsync();
        if (Available is { } release) Announce($"{release.Version}", release.Version);
    }

    public async Task CheckAsync()
    {
        if (!edition.UpdatesItself) return;
        _checkedAt = clock.GetUtcNow();
        if (await feed.GetLatestAsync() is not { } latest)
        {
            Latest = Available?.Version;
            return;
        }

        var version = Simplify(latest.Version);
        Latest = version;
        Available = version > CurrentVersion ? latest with { Version = version } : null;
    }

    private void Announce(string name, Version version)
    {
        if (settings.Current.AnnouncedVersion == name) return;
        settings.Current.AnnouncedVersion = name;
        settings.Save();
        Found?.Invoke(this, version);
    }

    private static Version Simplify(Version version) => new(version.Major, version.Minor, Math.Max(0, version.Build));
}
