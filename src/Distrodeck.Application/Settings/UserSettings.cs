using System.Text.Json.Serialization;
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
    private const int OldTextSize = 14;
    private const int OldLinesKept = 10_000;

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
    // Zero follows the terminal of Windows.
    public int TerminalTextSize { get; set; }
    public int TerminalLinesKept { get; set; }
    public double TerminalHeight { get; set; } = 300;

    // Up to 1.1.0. They were saved even by those who never chose them.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TerminalFontSize { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? TerminalHistoryLines { get; set; }

    public int AuditDays { get; set; } = 90;

    // Null until the user answers.
    public bool? SharesStatistics { get; set; }

    public void Upgrade()
    {
        Backup.Upgrade();
        if (TerminalFontSize is { } size and not OldTextSize) TerminalTextSize = size;
        if (TerminalHistoryLines is { } lines and not OldLinesKept) TerminalLinesKept = lines;
        (TerminalFontSize, TerminalHistoryLines) = (null, null);
    }

    public void RestorePreferences()
    {
        var defaults = new UserSettings();
        (NotifyWhenIdle, IdleMinutes, NotifyWhenBusy, NotifyNewVersion) = (defaults.NotifyWhenIdle, defaults.IdleMinutes, defaults.NotifyWhenBusy, defaults.NotifyNewVersion);
        BusyPercent = defaults.BusyPercent;
        (Terminal, Editor, Theme, Language) = (defaults.Terminal, defaults.Editor, defaults.Theme, defaults.Language);
        (RunsCommandsInside, TerminalTextSize, TerminalLinesKept, TerminalHeight) =
            (defaults.RunsCommandsInside, defaults.TerminalTextSize, defaults.TerminalLinesKept, defaults.TerminalHeight);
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
