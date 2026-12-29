using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Settings;
using Distrodeck.Domain.Distributions;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Settings;

namespace Distrodeck.Presentation.Distributions;

public sealed class DistributionOptions(ISettingsStore settings, StartupSwitch startup, IDialogService dialogs)
{
    public string NoteOf(Distribution d) => settings.Current.Preferences.GetValueOrDefault(d.Name)?.Note ?? "";

    public IReadOnlyList<ActionViewModel> BuildActions(Distribution d, Action refresh)
    {
        var startsWithApp = settings.Current.Preferences.GetValueOrDefault(d.Name)?.StartsWithApp == true;
        return
        [
            new(Strings.NoteWithEllipsis, Glyphs.Edit, new RelayCommand(() => Run(() => EditNote(d), refresh))),
            startsWithApp
                ? new(Strings.StopStartingWithWindows, Glyphs.Stop, new RelayCommand(() => Run(() => SetStart(d, false), refresh)))
                : new(Strings.StartItWithWindows, Glyphs.Play, new RelayCommand(() => Run(() => EnableStart(d), refresh))),
        ];
    }

    private static void Run(Action change, Action refresh)
    {
        change();
        refresh();
    }

    private void EditNote(Distribution d)
    {
        if (dialogs.ShowForm(new(Strings.NoteTitle.With(d.Name), Strings.Save, [new(Strings.Note, NoteOf(d))])) is not { Values: [var note] }) return;
        settings.Current.GetPreferences(d.Name).Note = note;
        settings.Save();
    }

    private void EnableStart(Distribution d)
    {
        if (!dialogs.Confirm(Strings.StartItWithWindowsTitle.With(d.Name), Strings.StartItWithWindowsMessage, Strings.Continue)) return;
        if (startup.TrySet(true)) SetStart(d, true);
    }

    private void SetStart(Distribution d, bool startsWithApp)
    {
        settings.Current.GetPreferences(d.Name).StartsWithApp = startsWithApp;
        settings.Save();
    }
}
