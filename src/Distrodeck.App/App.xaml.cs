using System.Globalization;
using System.Windows;
using System.Windows.Threading;
using Distrodeck.App.Services;
using Distrodeck.App.Views;
using Distrodeck.Application;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Statistics;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Infrastructure;
using Distrodeck.Presentation;
using Distrodeck.Presentation.Backups;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Snapshots;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.App;

public partial class App : System.Windows.Application
{
    private const string TrayOnlyArgument = "--tray";
    private const string ExitArgument = "--exit"; // used by the uninstaller

    private ServiceProvider? _services;
    private SingleInstance? _instance;
    private bool _isShowingError;

    // Not async: the language set inside an async method is lost when it returns, and part of the window would follow Windows.
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args.Contains(ExitArgument))
        {
            SingleInstance.EndOther();
            Shutdown();
            return;
        }

        _instance = SingleInstance.Claim();
        if (_instance is null)
        {
            Shutdown();
            return;
        }

        try
        {
            _services = BuildServices(_instance);
            ApplyPreferences(_services);
        }
        catch (Exception error)
        {
            EndFailedStart(error);
            return;
        }

        _ = OpenAsync(_services, _instance, showWindow: !e.Args.Contains(TrayOnlyArgument));
    }

    private async Task OpenAsync(ServiceProvider services, SingleInstance instance, bool showWindow)
    {
        SplashWindow? splash = null;
        try
        {
            if (showWindow) await (splash = new()).ShowAsync();
            await StartAsync(services, instance, showWindow);
            splash?.Close();
        }
        catch (Exception error)
        {
            splash?.Close();
            EndFailedStart(error);
        }
    }

    private void EndFailedStart(Exception error)
    {
        _services?.Dispose();
        _services = null;
        new ErrorWindow(Strings.StartupFailed, error).ShowDialog();
        Shutdown(1);
    }

    private async Task StartAsync(ServiceProvider services, SingleInstance instance, bool showWindow)
    {
        var windows = services.GetRequiredService<WindowManager>();
        var watcher = services.GetRequiredService<VmWatcher>();
        services.GetRequiredService<BackgroundJobs>().Start();
        services.GetRequiredService<TrayIcon>().Show();
        watcher.Tick();
        if (showWindow) windows.Show();

        DispatcherUnhandledException += ShowUnhandledError;
        instance.ActivationRequested += (_, _) => Dispatcher.BeginInvoke(windows.Show);
        instance.ExitRequested += (_, _) => Dispatcher.BeginInvoke(services.GetRequiredService<TrayMenu>().Exit);
        StartSampling(watcher, services.GetRequiredService<ShellViewModel>(), windows);
        await Dispatcher.Yield(DispatcherPriority.ContextIdle);
    }

    private static void ApplyPreferences(ServiceProvider services)
    {
        var settings = services.GetRequiredService<ISettingsStore>().Current;
        services.GetRequiredService<IAppHost>().ApplyTheme(settings.Theme);
        if (settings.Language.Length == 0) return;
        var culture = CultureInfo.CreateSpecificCulture(settings.Language);
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture = culture;
        if (CultureInfo.CurrentCulture.TwoLetterISOLanguageName != culture.TwoLetterISOLanguageName)
            CultureInfo.CurrentCulture = CultureInfo.DefaultThreadCurrentCulture = culture;
    }

    private static ServiceProvider BuildServices(SingleInstance instance) => new ServiceCollection()
        .AddApplication()
        .AddInfrastructure()
        .AddPresentation()
        .AddSingleton<IDialogService, WpfDialogService>()
        .AddSingleton<IClipboard, WpfClipboard>()
        .AddSingleton<IAppHost>(new AppHost(instance))
        .AddSingleton<WindowManager>()
        .AddSingleton<TrayMenu>()
        .AddSingleton<TrayIcon>()
        .AddTransient<ShellWindow>()
        .BuildServiceProvider();

    private void ShowUnhandledError(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        e.Handled = true;
        if (_services is not { } services) return;
        services.GetRequiredService<StatisticsRecorder>().CountError(e.Exception);
        if (services.GetRequiredService<WindowManager>().IsOpen) services.GetRequiredService<Notifier>().Show(ErrorDescriber.Describe(e.Exception), NotificationKind.Error);
        else if (!_isShowingError) Dispatcher.BeginInvoke(() => ShowError(e.Exception));
    }

    private void ShowError(Exception error)
    {
        if (_isShowingError) return;
        _isShowingError = true;
        new ErrorWindow(Strings.UnexpectedError, error).ShowDialog();
        _isShowingError = false;
    }

    protected override void OnExit(ExitEventArgs e)
    {
        _services?.GetRequiredService<UsageRecorder>().Save();
        _services?.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private static void StartSampling(VmWatcher watcher, ShellViewModel shell, WindowManager windows)
    {
        var timer = new DispatcherTimer { Interval = VmWatcher.Interval };
        timer.Tick += async (_, _) =>
        {
            watcher.Tick();
            if (windows.IsOpen) await shell.OnSampledAsync(windows.IsActive);
        };
        timer.Start();
    }
}
