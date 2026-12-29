using System.Runtime.Versioning;
using Distrodeck.Application.Activity;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Maintenance;
using Distrodeck.Application.Product;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Snapshots;
using Distrodeck.Application.Statistics;
using Distrodeck.Application.Terminals;
using Distrodeck.Application.Tools;
using Distrodeck.Application.Updates;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Infrastructure.Desktop;
using Distrodeck.Infrastructure.Machine;
using Distrodeck.Infrastructure.Settings;
using Distrodeck.Infrastructure.Statistics;
using Distrodeck.Infrastructure.Updates;
using Distrodeck.Infrastructure.Wsl;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.Infrastructure;

public static class DependencyInjection
{
    [SupportedOSPlatform("windows")]
    public static IServiceCollection AddInfrastructure(this IServiceCollection services)
    {
        if (PackageIdentity.Exists) DataImport.Run(AppPaths.ClassicData, AppPaths.Data);
        return services.AddAdapters().AddEdition(PackageIdentity.Exists);
    }

    // What changes in the package of the Microsoft Store.
    [SupportedOSPlatform("windows")]
    internal static IServiceCollection AddEdition(this IServiceCollection services, bool isPackaged)
    {
        services.AddSingleton(new AppEdition(isPackaged, AppPaths.Cache));
        return isPackaged ? services.AddSingleton<IStartupRegistration, PackageStartup>() : services.AddSingleton<IStartupRegistration, RegistryStartup>();
    }

    [SupportedOSPlatform("windows")]
    private static IServiceCollection AddAdapters(this IServiceCollection services) => services
        .AddSingleton(_ => new WslProgram())
        .AddSingleton<WslCli>()
        .AddSingleton<IWslProbe, WslProbe>()
        .AddSingleton(_ => ProgramFinder.ForThisComputer())
        .AddSingleton<IDistributionGateway, WslDistributionGateway>()
        .AddSingleton<IWorkspaceGateway, WslWorkspaceGateway>()
        .AddSingleton<IToolGateway, WslToolGateway>()
        .AddSingleton<IContainerGateway, WslContainerGateway>()
        .AddSingleton<IActivityGateway, WslActivityGateway>()
        .AddSingleton<IMaintenanceGateway, WslMaintenanceGateway>()
        .AddSingleton<ISnapshotGateway, WslSnapshotGateway>()
        .AddSingleton<ICommandLauncher, LinuxCommandLauncher>()
        .AddSingleton<ICommandLauncher, RootCommandLauncher>()
        .AddSingleton<ICommandLauncher, WindowsCommandLauncher>()
        .AddSingleton<ITerminalHost, PseudoConsoleHost>()
        .AddSingleton<TerminalLauncher>()
        .AddSingleton<ITerminalLooks, WindowsTerminalLooks>()
        .AddSingleton<IDesktop, WindowsDesktop>()
        .AddSingleton<IInstalledPrograms, InstalledPrograms>()
        .AddSingleton<IVmMonitor, VmProcessMonitor>()
        .AddSingleton<IVmConfiguration>(_ => new WslConfigFile())
        .AddSingleton<IDiskSpace, VolumeInfo>()
        .AddSingleton<IVirtualDisk, VirtualDisk>()
        .AddSingleton<IBackupFiles, BackupFiles>()
        .AddSingleton<ISecretStore>(_ => new ProtectedSecretStore())
        .AddSingleton<IUsageStore>(_ => new JsonUsageStore())
        .AddSingleton<IAuditStore>(_ => new JsonAuditStore())
        .AddSingleton<ITemplateFiles, JsonTemplateFiles>()
        .AddSingleton<ITextFiles, TextFiles>()
        .AddSingleton<IReleaseFeed, GitHubReleaseFeed>()
        .AddSingleton<IVersionFeed, WebVersionFeed>()
        .AddSingleton<IStatisticsSender>(_ => new AptabaseSender(ProductInfo.StatisticsKey))
        .AddSingleton<IWslVersion, WslVersionReader>()
        .AddSingleton<IAppInstaller>(_ => new SetupInstaller(AppContext.BaseDirectory))
        .AddSingleton<ISettingsStore, JsonSettingsStore>();
}
