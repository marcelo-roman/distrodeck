using System.Runtime.CompilerServices;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Product;
using Distrodeck.Application.Settings;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Statistics;

namespace Distrodeck.Presentation.Settings;

public sealed partial class SettingsViewModel(
    ISettingsStore settings, StartupSwitch startup, AppEdition edition, IInstalledPrograms programs, IAppHost host, IDesktop desktop, IDialogService dialogs, AuditTrail audit, StatisticsViewModel statistics, Notifier notifier) : PageViewModel
{
    public override string Title => Strings.Settings;
    public override string Glyph => Glyphs.Settings;

    public IReadOnlyList<Option<AppTheme>> Themes { get; } =
        [new(AppTheme.System, Strings.SameAsWindows), new(AppTheme.Light, Strings.ThemeLight), new(AppTheme.Dark, Strings.ThemeDark)];

    public IReadOnlyList<Option<string>> Languages { get; } = [new("", Strings.SameAsWindows), new("en", "English"), new("pt-BR", "Português (Brasil)")];

    public IReadOnlyList<Option<int>> IdleOptions { get; } =
        [new(15, Strings.Minutes.With(15)), new(30, Strings.Minutes.With(30)), new(60, Strings.Hours.With(1)), new(120, Strings.Hours.With(2))];

    public IReadOnlyList<Option<int>> BusyOptions { get; } = [.. new[] { 25, 50, 75, 90 }.Select(p => new Option<int>(p, $"{p}%"))];

    public string BusyDetail { get; } = Strings.BusyNotificationDetail.With(VmWatcher.HistorySpan.TotalMinutes);

    private static Option<int> SameAsTerminal => new(0, Strings.SameAsWindowsTerminal);

    public IReadOnlyList<Option<int>> FontSizes { get; } = [SameAsTerminal, .. new[] { 11, 12, 13, 14, 16, 18, 20 }.Select(s => new Option<int>(s, $"{s} px"))];

    public IReadOnlyList<Option<int>> HistorySizes { get; } = [SameAsTerminal, .. new[] { 1_000, 5_000, 10_000, 50_000 }.Select(l => new Option<int>(l, Strings.Lines.With(l)))];

    public IReadOnlyList<Option<int>> AuditPeriods { get; } = [.. new[] { 30, 90, 180, 365 }.Select(d => new Option<int>(d, Strings.Days.With(d)))];

    [ObservableProperty]
    public partial IReadOnlyList<Option<TerminalApp>> Terminals { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<Option<EditorApp>> Editors { get; private set; } = [];

    public StatisticsViewModel Statistics { get; } = statistics;

    private UserSettings Current => settings.Current;

    public AppTheme Theme
    {
        get => Current.Theme;
        set
        {
            Save(() => Current.Theme = value);
            host.ApplyTheme(value);
        }
    }

    public string Language
    {
        get => Current.Language;
        set
        {
            if (value == Current.Language) return;
            Save(() => Current.Language = value);
            if (dialogs.Confirm(Strings.RestartAppTitle, Strings.RestartAppMessage, Strings.Restart)) host.Restart();
        }
    }

    public bool StartWithWindows
    {
        get => startup.IsOn;
        set
        {
            startup.TrySet(value);
            OnPropertyChanged();
        }
    }

    public bool AnnouncesVersions => edition.UpdatesItself;
    public bool NotifyNewVersion { get => Current.NotifyNewVersion; set => Save(() => Current.NotifyNewVersion = value); }
    public bool NotifyWhenIdle { get => Current.NotifyWhenIdle; set => Save(() => Current.NotifyWhenIdle = value); }
    public int IdleMinutes { get => Current.IdleMinutes; set => Save(() => Current.IdleMinutes = value); }
    public bool NotifyWhenBusy { get => Current.NotifyWhenBusy; set => Save(() => Current.NotifyWhenBusy = value); }
    public int BusyPercent { get => Current.BusyPercent; set => Save(() => Current.BusyPercent = value); }
    public TerminalApp Terminal { get => Current.Terminal; set => Save(() => Current.Terminal = value); }
    public EditorApp Editor { get => Current.Editor; set => Save(() => Current.Editor = value); }
    public bool RunsCommandsInside { get => Current.RunsCommandsInside; set => Save(() => Current.RunsCommandsInside = value); }
    public int TerminalTextSize { get => Current.TerminalTextSize; set => Save(() => Current.TerminalTextSize = value); }
    public int TerminalLinesKept { get => Current.TerminalLinesKept; set => Save(() => Current.TerminalLinesKept = value); }

    public int AuditDays
    {
        get => Current.AuditDays;
        set
        {
            Save(() => Current.AuditDays = value);
            audit.Prune();
        }
    }

    public override void Refresh()
    {
        Terminals = [.. programs.FindTerminals().Append(Terminal).Distinct().Order().Select(t => new Option<TerminalApp>(t, ProgramNames.Describe(t)))];
        Editors = [.. programs.FindEditors().Append(Editor).Distinct().Order().Select(e => new Option<EditorApp>(e, ProgramNames.Describe(e)))];
        OnPropertyChanged(string.Empty);
    }

    private void Save(Action change, [CallerMemberName] string property = "")
    {
        change();
        settings.Save();
        OnPropertyChanged(property);
    }

    [RelayCommand]
    private Task OpenDataFolder() => notifier.RunAsync(desktop.OpenDataFolder);

    [RelayCommand]
    private void RestorePreferences()
    {
        if (!dialogs.Confirm(Strings.RestorePreferencesTitle, Strings.RestorePreferencesMessage, Strings.Restore)) return;
        var language = Current.Language;
        Current.RestorePreferences();
        settings.Save();
        host.ApplyTheme(Theme);
        Refresh();
        if (language != Current.Language) host.Restart();
    }
}
