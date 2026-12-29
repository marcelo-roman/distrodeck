using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.VirtualMachine;

public sealed class ProfilesViewModel : ListPageViewModel
{
    private const int MinimumMemory = 1;

    private readonly ProfileService _profiles;
    private readonly ProfileSwitcher _switcher;
    private readonly IDialogService _dialogs;
    private readonly long _hostMemoryGigabytes = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes >> 30;

    public ProfilesViewModel(ProfileService profiles, ProfileSwitcher switcher, VmOptionsEditor options, IDialogService dialogs, IDesktop desktop, Notifier notifier)
    {
        (_profiles, _switcher, _dialogs) = (profiles, switcher, dialogs);
        profiles.CreateDefaults(Strings.ProfileFull, Strings.ProfileLight, Strings.ProfileMinimal, _hostMemoryGigabytes << 30, Environment.ProcessorCount);
        MainAction = Action(Strings.NewProfile, Glyphs.Add, new RelayCommand(() => Edit(null)));
        HeaderActions =
        [
            Action(Strings.VmOptionsWithEllipsis, Glyphs.Settings, new AsyncRelayCommand(options.EditAsync)),
            Action(Strings.EditWslConfig, Glyphs.Edit, new AsyncRelayCommand(() => notifier.RunAsync(desktop.EditVmConfiguration))),
        ];
    }

    public override string Title => Strings.Profiles;
    public override string Glyph => Glyphs.Profile;
    public override string SearchPrompt => Strings.SearchProfile;

    protected override EmptyState DescribeEmpty() => new(Glyph, Strings.NoProfiles, Strings.NoProfilesText, MainAction);
    protected override string DescribePage() => Strings.ProfilesSubtitle;

    protected override IEnumerable<RowViewModel> BuildRows() => _profiles.Profiles.Where(p => Matches(p.Name)).Select(BuildRow);

    private RowViewModel BuildRow(VmProfile p)
    {
        var use = Action(Strings.Use, Glyphs.Success, new AsyncRelayCommand(async () =>
        {
            await _switcher.ApplyAsync(p);
            Refresh();
        }));
        var isCurrent = _profiles.IsCurrent(p);
        return new()
        {
            Key = p.Name,
            Name = p.Name,
            Glyph = Glyph,
            Description = Strings.ProfileDetail.With(p.MemoryGigabytes, p.Processors),
            Badge = isCurrent ? Strings.InUse : null,
            PrimaryCommand = isCurrent ? null : use.Command,
            Actions = isCurrent ? [] : [use],
            MoreActions =
            [
                Action(Strings.Edit, Glyphs.Edit, new RelayCommand(() => Edit(p))),
                Action(Strings.DeleteWithEllipsis, Glyphs.Delete, new RelayCommand(() => Delete(p))),
            ],
        };
    }

    private void Edit(VmProfile? profile)
    {
        var result = _dialogs.ShowForm(new(profile is null ? Strings.NewProfile : Strings.EditProfile, Strings.Save,
        [
            new(Strings.Name, profile?.Name ?? ""),
            new(Strings.MemoryInGigabytes.With(_hostMemoryGigabytes), $"{profile?.MemoryGigabytes ?? 4}"),
            new(Strings.CoresAvailable.With(Environment.ProcessorCount), $"{profile?.Processors ?? 2}"),
        ])
        {
            Message = Strings.EditProfileMessage,
            Validate = r => Validate(r, profile),
        });
        if (result is null) return;
        _profiles.Save(new(result.Values[0], int.Parse(result.Values[1]), int.Parse(result.Values[2])), profile);
        Refresh();
    }

    private string? Validate(FormResult form, VmProfile? edited)
    {
        var name = form.Values[0];
        if (name.Length == 0) return Strings.NameRequired;
        if (_profiles.Profiles.Any(p => p != edited && p.Name.Equals(name, StringComparison.CurrentCultureIgnoreCase))) return Strings.ProfileNameTaken;
        var isInRange = IsBetween(form.Values[1], MinimumMemory, _hostMemoryGigabytes) && IsBetween(form.Values[2], 1, Environment.ProcessorCount);
        return isInRange ? null : Strings.ProfileOutOfRange;
    }

    private static bool IsBetween(string text, long minimum, long maximum) => int.TryParse(text, out var value) && value >= minimum && value <= maximum;

    private void Delete(VmProfile profile)
    {
        if (!_dialogs.Confirm(Strings.DeleteTitle.With(profile.Name), Strings.CannotBeUndone, Strings.Delete)) return;
        _profiles.Remove(profile);
        Refresh();
    }
}
