using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Sessions;
using Distrodeck.Application.Snapshots;
using Distrodeck.Application.Statistics;
using Distrodeck.Application.Tools;
using Distrodeck.Application.Updates;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddSingleton<AuditTrail>()
        .AddSingleton<DistributionService>()
        .AddSingleton<WorkspaceService>()
        .AddSingleton<ToolService>()
        .AddSingleton<WslUpdates>()
        .AddSingleton<CommandService>()
        .AddSingleton<VmWatcher>()
        .AddSingleton<DistributionMonitor>()
        .AddBackgroundJob<WslConnection>()
        .AddSingleton<BackgroundJobs>()
        .AddBackgroundJob<UsageRecorder>()
        .AddBackgroundJob<WslObserver>()
        .AddSingleton<ProfileService>()
        .AddSingleton<BackupService>()
        .AddSingleton<TemplateService>()
        .AddSingleton<SnapshotService>()
        .AddSingleton<SessionRecords>()
        .AddSingleton<WorkSessionService>()
        .AddBackgroundJob<StatisticsRecorder>()
        .AddBackgroundJob<UpdateChecker>();

    public static IServiceCollection AddBackgroundJob<T>(this IServiceCollection services) where T : class, IBackgroundJob => services
        .AddSingleton<T>()
        .AddSingleton<IBackgroundJob>(provider => provider.GetRequiredService<T>());
}
