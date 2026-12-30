using Distrodeck.Application.Distributions;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Sessions;

namespace Distrodeck.Application.Sessions;

public sealed class SessionRecords(ISettingsStore settings, VmWatcher watcher)
{
    public WorkSession? Find(SessionPlace place) => FindPreferences(place.Distribution)?.Sessions.GetValueOrDefault(place.Directory);

    public void Save(SessionPlace place, WorkSession session)
    {
        settings.Current.GetPreferences(place.Distribution).Sessions[place.Directory] = session;
        settings.Save();
    }

    public void Remove(SessionPlace place)
    {
        if (FindPreferences(place.Distribution)?.Sessions.Remove(place.Directory) == true) settings.Save();
    }

    public OpenSession? FindOpen(SessionPlace place) => Read(place) is { } open && !open.HasEnded(watcher.Current) ? open : null;

    public IReadOnlyList<(SessionPlace Place, OpenSession Session)> ListOpen() =>
    [
        .. from preferences in settings.Current.Preferences
           from open in preferences.Value.OpenSessions
           where !open.Value.HasEnded(watcher.Current)
           select (new SessionPlace(preferences.Key, open.Key), open.Value),
    ];

    // Also while it opens, when the last sample may be from before WSL started.
    internal OpenSession? Read(SessionPlace place) => FindPreferences(place.Distribution)?.OpenSessions.GetValueOrDefault(place.Directory);

    internal void Keep(SessionPlace place, OpenSession session)
    {
        settings.Current.GetPreferences(place.Distribution).OpenSessions[place.Directory] = session;
        settings.Save();
    }

    internal void Forget(SessionPlace place)
    {
        if (FindPreferences(place.Distribution)?.OpenSessions.Remove(place.Directory) == true) settings.Save();
    }

    private DistributionPreferences? FindPreferences(string distribution) => settings.Current.Preferences.GetValueOrDefault(distribution);
}
