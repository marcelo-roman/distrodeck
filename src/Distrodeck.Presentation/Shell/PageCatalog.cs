using Distrodeck.Presentation.About;
using Distrodeck.Presentation.Activity;
using Distrodeck.Presentation.Audit;
using Distrodeck.Presentation.Backups;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Home;
using Distrodeck.Presentation.Maintenance;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Settings;
using Distrodeck.Presentation.Snapshots;
using Distrodeck.Presentation.Tools;
using Distrodeck.Presentation.Updates;
using Distrodeck.Presentation.VirtualMachine;
using Distrodeck.Presentation.Workspaces;

namespace Distrodeck.Presentation.Shell;

public sealed class PageCatalog(
    HomeViewModel home, DistributionsViewModel distributions, ProfilesViewModel profiles, BackupsViewModel backups, SnapshotsViewModel snapshots,
    ActivityViewModel activity, PortsViewModel ports, CleanupViewModel cleanup, HealthViewModel health,
    ProjectsViewModel projects, CommandsViewModel commands, ToolsViewModel tools, AliasesViewModel aliases,
    UpdatesViewModel updates, AuditViewModel audit, SettingsViewModel settings, AboutViewModel about)
{
    public HomeViewModel Home { get; } = home;
    public DistributionsViewModel Distributions { get; } = distributions;
    public ActivityViewModel Activity { get; } = activity;
    public ProjectsViewModel Projects { get; } = projects;
    public UpdatesViewModel Updates { get; } = updates;
    public SettingsViewModel Settings { get; } = settings;
    public AboutViewModel About { get; } = about;

    public IReadOnlyList<PageViewModel> Main { get; } =
        [home, distributions, profiles, backups, snapshots, activity, ports, cleanup, health, projects, commands, tools, aliases];

    public IReadOnlyList<PageViewModel> Footer { get; } = [updates, audit, settings, about];

    public IEnumerable<PageViewModel> All => Main.Concat(Footer);
}
