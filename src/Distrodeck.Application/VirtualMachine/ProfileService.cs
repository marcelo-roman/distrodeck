using Distrodeck.Application.Audit;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.VirtualMachine;

public sealed class ProfileService(IVmConfiguration configuration, ISettingsStore settings, AuditTrail audit)
{
    public IReadOnlyList<VmProfile> Profiles => settings.Current.Profiles;

    public bool IsCurrent(VmProfile profile) => profile.Matches(configuration.ReadLimits());

    public void Apply(VmProfile profile) =>
        audit.Track(AuditAction.WslLimitsChanged, profile.Name, () => configuration.Apply(profile), $"{profile.MemoryGigabytes} GB, {profile.Processors} CPU");

    public VmOptions ReadOptions() => configuration.ReadOptions();

    public void Apply(VmOptions options) => audit.Track(AuditAction.WslLimitsChanged, ".wslconfig", () => configuration.Apply(options), $"{options}");

    public void CreateDefaults(string fullName, string lightName, string minimalName, long hostMemoryBytes, int hostProcessors)
    {
        if (Profiles.Count > 0) return;
        var limits = configuration.ReadLimits();
        var memory = (int)Math.Max(4, (limits.MemoryBytes ?? hostMemoryBytes / 2) >> 30);
        var processors = Math.Max(2, limits.Processors ?? hostProcessors);
        settings.Current.Profiles =
        [
            new(fullName, memory, processors),
            new(lightName, Math.Max(3, memory / 2), Math.Max(2, processors / 2)),
            new(minimalName, Math.Max(2, memory / 4), Math.Max(1, processors / 4)),
        ];
        settings.Save();
    }

    public void Save(VmProfile profile, VmProfile? previous)
    {
        var index = previous is null ? -1 : settings.Current.Profiles.IndexOf(previous);
        if (index >= 0) settings.Current.Profiles[index] = profile;
        else settings.Current.Profiles.Add(profile);
        settings.Save();
    }

    public void Remove(VmProfile profile)
    {
        settings.Current.Profiles.Remove(profile);
        settings.Save();
    }
}
