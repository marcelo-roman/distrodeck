using Distrodeck.Application.Backups;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Snapshots;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.Settings;

public sealed class UserSettings
{
    public bool NotifyWhenIdle { get; set; } = true;
    public int IdleMinutes { get; set; } = 30;
    public bool NotifyWhenBusy { get; set; } = true;
    public int BusyPercent { get; set; } = 50;
    public List<VmProfile> Profiles { get; set; } = [];
    public BackupPlan Backup { get; set; } = new();
    public SnapshotPlan Snapshots { get; set; } = new();
    public TerminalApp Terminal { get; set; }
    public EditorApp Editor { get; set; }
    public string? SelectedDistribution { get; set; }
    public List<SavedCommand> Commands { get; set; } = [];

    public Dictionary<string, WorkspaceSnapshot> Workspaces { get; set; } = [];

    public Dictionary<string, DistributionPreferences> Preferences { get; set; } = [];

    public Dictionary<string, TablePreferences> Tables { get; set; } = [];

    public bool NotifyNewVersion { get; set; } = true;
    public string? AnnouncedVersion { get; set; }

    public AppTheme Theme { get; set; }

    public string Language { get; set; } = "";

    public bool RunsCommandsInside { get; set; } = true;
    public int TerminalFontSize { get; set; } = 14;
    public int TerminalHistoryLines { get; set; } = 10_000;
    public double TerminalHeight { get; set; } = 300;

    public int AuditDays { get; set; } = 90;

    // Null until the user answers.
    public bool? SharesStatistics { get; set; }

    public void RestorePreferences()
    {
        var defaults = new UserSettings();
        (NotifyWhenIdle, IdleMinutes, NotifyWhenBusy, NotifyNewVersion) = (defaults.NotifyWhenIdle, defaults.IdleMinutes, defaults.NotifyWhenBusy, defaults.NotifyNewVersion);
        BusyPercent = defaults.BusyPercent;
        (Terminal, Editor, Theme, Language) = (defaults.Terminal, defaults.Editor, defaults.Theme, defaults.Language);
        (RunsCommandsInside, TerminalFontSize, TerminalHistoryLines, TerminalHeight) =
            (defaults.RunsCommandsInside, defaults.TerminalFontSize, defaults.TerminalHistoryLines, defaults.TerminalHeight);
        AuditDays = defaults.AuditDays;
    }

    public DistributionPreferences GetPreferences(string distribution)
    {
        if (!Preferences.TryGetValue(distribution, out var preferences)) Preferences[distribution] = preferences = new();
        return preferences;
    }

    public void Forget(string distribution)
    {
        Workspaces.Remove(distribution);
        Preferences.Remove(distribution);
        Backup.Distributions.Remove(distribution);
        Backup.LastRuns.Remove(distribution);
    }

    public WorkspaceSnapshot GetWorkspace(string distribution)
    {
        if (!Workspaces.TryGetValue(distribution, out var workspace)) Workspaces[distribution] = workspace = new();
        return workspace;
    }
}
