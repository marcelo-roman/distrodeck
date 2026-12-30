using Distrodeck.Application;
using Distrodeck.Application.Sessions;
using Distrodeck.Presentation.About;
using Distrodeck.Presentation.Activity;
using Distrodeck.Presentation.Audit;
using Distrodeck.Presentation.Backups;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Home;
using Distrodeck.Presentation.Maintenance;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Sessions;
using Distrodeck.Presentation.Settings;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Snapshots;
using Distrodeck.Presentation.Statistics;
using Distrodeck.Presentation.Terminals;
using Distrodeck.Presentation.Tools;
using Distrodeck.Presentation.Updates;
using Distrodeck.Presentation.VirtualMachine;
using Distrodeck.Presentation.Workspaces;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.Presentation;

public static class DependencyInjection
{
    public static IServiceCollection AddPresentation(this IServiceCollection services) => services
        .AddPresentationServices()
        .AddPages()
        .AddSingleton<PageCatalog>()
        .AddSingleton<ShellSearch>()
        .AddSingleton<ReadAhead>()
        .AddSingleton<TableMemory>()
        .AddSingleton<ShellViewModel>();

    private static IServiceCollection AddPresentationServices(this IServiceCollection services) => services
        .AddSingleton<Notifier>()
        .AddSingleton<StatisticsViewModel>()
        .AddSingleton<DistributionSession>()
        .AddSingleton<TerminalPanelViewModel>()
        .AddSingleton<CommandRunner>()
        .AddSingleton<ISessionTerminal, SessionTerminal>()
        .AddSingleton<SessionForm>()
        .AddSingleton<SessionActions>()
        .AddSingleton<ToolJobs>()
        .AddSingleton<ToolInstaller>()
        .AddSingleton<AppUpdate>()
        .AddSingleton<ProfileSwitcher>()
        .AddSingleton<VmOptionsEditor>()
        .AddSingleton<StartupSwitch>()
        .AddSingleton<DistributionOptions>()
        .AddBackgroundJob<DistributionStarter>()
        .AddBackgroundJob<BackupScheduler>()
        .AddBackgroundJob<SnapshotRunner>()
        .AddSingleton<SnapshotSetup>();

    private static IServiceCollection AddPages(this IServiceCollection services) => services
        .AddSingleton<ContainerListViewModel>()
        .AddSingleton<HomeViewModel>()
        .AddSingleton<DistributionsViewModel>()
        .AddSingleton<ProfilesViewModel>()
        .AddSingleton<BackupsViewModel>()
        .AddSingleton<SnapshotsViewModel>()
        .AddSingleton<ActivityViewModel>()
        .AddSingleton<PortsViewModel>()
        .AddSingleton<CleanupViewModel>()
        .AddSingleton<HealthViewModel>()
        .AddSingleton<ProjectsViewModel>()
        .AddSingleton<CommandsViewModel>()
        .AddSingleton<ToolsViewModel>()
        .AddSingleton<AliasesViewModel>()
        .AddSingleton<UpdatesViewModel>()
        .AddSingleton<AuditViewModel>()
        .AddSingleton<SettingsViewModel>()
        .AddSingleton<AboutViewModel>();
}
