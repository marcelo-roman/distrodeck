using System.Runtime.Versioning;
using Distrodeck.Application;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Commands;
using Distrodeck.Application.Desktop;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Product;
using Distrodeck.Application.Settings;
using Distrodeck.Application.Terminals;
using Distrodeck.Application.Tools;
using Distrodeck.Application.Updates;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Application.Workspaces;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Tools;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;
using Distrodeck.Infrastructure;
using Distrodeck.Presentation;
using Distrodeck.Presentation.About;
using Distrodeck.Presentation.Backups;
using Distrodeck.Presentation.Commands;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Dialogs;
using Distrodeck.Presentation.Distributions;
using Distrodeck.Presentation.Maintenance;
using Distrodeck.Presentation.Notifications;
using Distrodeck.Presentation.Pages;
using Distrodeck.Presentation.Resources;
using Distrodeck.Presentation.Settings;
using Distrodeck.Presentation.Shell;
using Distrodeck.Presentation.Snapshots;
using Distrodeck.Presentation.Terminals;
using Distrodeck.Presentation.Tools;
using Distrodeck.Presentation.VirtualMachine;
using Distrodeck.Presentation.Workspaces;
using Microsoft.Extensions.DependencyInjection;

namespace Distrodeck.Tests;

public sealed class PresentationTests
{
    private readonly FakeDistributionGateway _gateway = new(Fakes.Distribution("Ubuntu", isDefault: true), Fakes.Distribution("Debian"), Fakes.Distribution("docker-desktop"));
    private readonly FakeDialogs _dialogs = new();
    private readonly FakeVm _vm = new();
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeLauncher _launcher = new();
    private readonly FakeTerminalHost _terminals = new();
    private readonly AuditTrail _audit;
    private readonly Notifier _notifier = new();
    private readonly FakeMaintenanceGateway _maintenance;
    private readonly FakeDesktop _desktop = new();
    private readonly FakeStartup _startup = new();
    private readonly VmWatcher _watcher;
    private readonly DistributionSession _session;
    private readonly DistributionService _distributions;

    public PresentationTests()
    {
        _maintenance = new(_gateway.Calls);
        _audit = new(new FakeAuditStore(), _settings, TimeProvider.System);
        _watcher = new(_vm, new FixedLimits(), _settings, TimeProvider.System);
        _distributions = new(_gateway, new FakeDiskSpace(1_000_000), new FakeVirtualDisk(_gateway.Calls), _maintenance, _settings, _audit, TimeProvider.System);
        _session = new(_distributions, new(new EmptyWorkspaceGateway(), _settings, _audit, TimeProvider.System), _watcher, new(new FakeProbe(), TimeProvider.System), _settings, _dialogs, _notifier);
    }

    [Fact]
    public async Task Listing_never_asks_wsl_anything_while_it_is_off()
    {
        await _session.RefreshAsync();
        Assert.Empty(_gateway.Calls);
        Assert.Equal(3, _session.All.Count);
    }

    [Fact]
    public async Task Distribution_of_another_program_is_listed_but_cannot_be_changed_or_selected()
    {
        var page = await OpenDistributionsAsync();
        Assert.Empty(Row(page, "docker-desktop").MoreActions);
        Assert.NotEmpty(Row(page, "Debian").MoreActions);
        Assert.Equal(["Ubuntu", "Debian"], _session.SelectableNames);
    }

    [Fact]
    public async Task Deleting_requires_the_exact_name()
    {
        var page = await OpenDistributionsAsync();
        _dialogs.Answer = "debian";
        await RunAsync(Row(page, "Debian"), Strings.DeleteWithEllipsis);
        Assert.DoesNotContain("delete Debian", _gateway.Calls);

        _dialogs.Answer = "Debian";
        await RunAsync(Row(page, "Debian"), Strings.DeleteWithEllipsis);
        Assert.Contains("delete Debian", _gateway.Calls);
    }

    [Theory]
    [InlineData("work", "ana", "secret", true)]
    [InlineData("Ubuntu", "ana", "secret", false)]
    [InlineData("work", "Ana", "secret", false)]
    [InlineData("work", "ana", "", false)]
    public async Task New_distribution_is_only_created_with_valid_answers(string name, string user, string password, bool isCreated)
    {
        var page = await OpenDistributionsAsync();
        _dialogs.Answers = ["Debian GNU/Linux", name, user, password];
        await ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)page.MainAction!.Command).ExecuteAsync(null);
        Assert.Equal(isCreated, _gateway.Calls.Contains($"install Debian {name}"));
    }

    [Fact]
    public async Task Clone_needs_a_new_name()
    {
        var page = await OpenDistributionsAsync();
        _dialogs.Answer = "ubuntu";
        await RunAsync(Row(page, "Debian"), Strings.CloneWithEllipsis);
        Assert.Empty(_gateway.Calls);

        _dialogs.Answer = "Copy";
        await RunAsync(Row(page, "Debian"), Strings.CloneWithEllipsis);
        Assert.Contains("clone Debian Copy", _gateway.Calls);
    }

    [Fact]
    public async Task Restart_asks_first()
    {
        TurnOn("Debian");
        var page = await OpenDistributionsAsync();
        _dialogs.Accepts = false;
        await RunAsync(Row(page, "Debian"), Strings.Restart);
        await _session.RestartWslAsync();
        Assert.DoesNotContain("stop Debian", _gateway.Calls);
        Assert.DoesNotContain("shutdown", _gateway.Calls);

        _dialogs.Accepts = true;
        await RunAsync(Row(page, "Debian"), Strings.Restart);
        await _session.RestartWslAsync();
        Assert.Equal(["stop Debian", "start Debian", "shutdown", "start Ubuntu"], _gateway.Calls.Where(c => c is not "running"));
    }

    [Theory]
    [InlineData("a.tar.gz", "stop Ubuntu")]
    [InlineData("a.vhdx", "shutdown")]
    public async Task Export_asks_before_stopping_and_stops_nothing_when_declined(string file, string firstStep)
    {
        TurnOn("Ubuntu");
        var page = await OpenDistributionsAsync();
        _gateway.Calls.Clear();
        (_dialogs.File, _dialogs.Accepts) = (file, false);
        await RunAsync(Row(page, "Ubuntu"), Strings.ExportBackup);
        Assert.DoesNotContain(firstStep, _gateway.Calls);

        _dialogs.Accepts = true;
        await RunAsync(Row(page, "Ubuntu"), Strings.ExportBackup);
        Assert.Equal([firstStep, $"export Ubuntu {file}"], _gateway.Calls.Where(c => c is not ("running" or "wait")));
    }

    [Fact]
    public async Task Command_for_a_stopped_distribution_only_runs_after_confirmation()
    {
        await _session.RefreshAsync();
        var runner = CreateRunner();
        _dialogs.Accepts = false;
        await runner.RunAsync(new("List", "ls"));
        Assert.Empty(_terminals.Started);

        _dialogs.Accepts = true;
        await runner.RunAsync(new("List", "ls"));
        Assert.Equal("Linux Ubuntu ls", Assert.Single(_terminals.Started).CommandLine);

        _settings.Current.RunsCommandsInside = false;
        await runner.RunAsync(new("List", "ls"));
        Assert.Equal(["Ubuntu: ls"], _launcher.Launched);
        Assert.Equal(AuditOutcome.Opened, _audit.Entries[0].Outcome);
    }

    [Fact]
    public async Task Saved_shutdown_command_goes_through_the_confirmation()
    {
        await _session.RefreshAsync();
        _dialogs.Accepts = false;
        await CreateRunner().RunAsync(new("Off", "wsl --shutdown", Target: CommandTarget.Windows));
        Assert.Equal(1, _dialogs.Asked);
        Assert.DoesNotContain("shutdown", _gateway.Calls);
    }

    [Fact]
    public async Task Only_one_long_operation_runs_at_a_time_and_blocks_the_shutdown()
    {
        var pending = new TaskCompletionSource();
        var first = _notifier.RunOperationAsync(() => pending.Task, "exporting", "done");
        Assert.False(await _notifier.RunOperationAsync(() => Task.CompletedTask, "moving", "done"));
        await _session.ShutdownWslAsync();
        Assert.DoesNotContain("shutdown", _gateway.Calls);

        pending.SetResult();
        Assert.True(await first);
        Assert.False(_notifier.IsBusy);
    }

    [Fact]
    public async Task Search_filters_the_rows_and_explains_an_empty_result()
    {
        var page = await OpenDistributionsAsync();
        page.SearchText = "deb";
        Assert.Equal("Debian", Assert.Single(page.Rows).Name);
        page.SearchText = "zzz";
        Assert.Equal(Strings.NothingFound, page.EmptyState?.Title);
    }

    [Fact]
    public async Task Selected_distribution_is_remembered()
    {
        await _session.RefreshAsync();
        _session.SelectedName = "Debian";
        Assert.Equal("Debian", _settings.Current.SelectedDistribution);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Every_dependency_of_the_window_is_registered()
    {
        using var services = new ServiceCollection().AddApplication().AddInfrastructure().AddPresentation()
            .AddSingleton<IDialogService>(_dialogs)
            .AddSingleton<IClipboard, FakeClipboard>()
            .AddSingleton<IAppHost, FakeAppHost>()
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true });
        var jobs = services.GetServices<IBackgroundJob>().ToList();
        Assert.Equal([services.GetRequiredService<WslConnection>(), services.GetRequiredService<UsageRecorder>(), services.GetRequiredService<WslObserver>(), services.GetRequiredService<Application.Statistics.StatisticsRecorder>(), services.GetRequiredService<UpdateChecker>(), services.GetRequiredService<DistributionStarter>(), services.GetRequiredService<BackupScheduler>(), services.GetRequiredService<SnapshotRunner>()], jobs);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("", true)]
    [InlineData("[wsl2]\nnetworkingMode=mirrored\n", true)]
    [InlineData("[wsl2]\nmemory=8GB\nprocessors=4\n", true)]
    [SupportedOSPlatform("windows")]
    public void Every_page_opens_before_and_after_the_first_sample(string wslConfig, bool isOn)
    {
        _vm.Current = isOn ? new(true, 1, 4L << 30, DateTime.Now) : VmSample.Off;
        using var services = CreateWindowServices(wslConfig);

        var shell = services.GetRequiredService<ShellViewModel>();
        OpenEveryPage(shell);
        services.GetRequiredService<VmWatcher>().Tick();
        OpenEveryPage(shell);
    }

    [Fact]
    [SupportedOSPlatform("windows")]
    public void Form_takes_the_place_of_the_page_until_it_is_accepted()
    {
        using var services = CreateWindowServices();
        var shell = services.GetRequiredService<ShellViewModel>();
        var form = shell.OpenForm(new("Name", "Save", [new("Name")]) { Validate = result => result.Values[0].Length == 0 ? "Empty" : null });
        Assert.Same(form, shell.Form);
        Assert.False(shell.IsPageVisible);

        form.Accept(new([""], false));
        Assert.Equal("Empty", form.Problem);
        Assert.Same(form, shell.Form);

        form.Accept(new(["dev"], false));
        Assert.Equal(["dev"], form.Result?.Values);
        Assert.True(shell.IsPageVisible);
    }

    [Theory]
    [InlineData("cancel")]
    [InlineData("same page")]
    [InlineData("other page")]
    [InlineData("search")]
    [InlineData("other form")]
    [SupportedOSPlatform("windows")]
    public void Leaving_a_form_cancels_it(string way)
    {
        using var services = CreateWindowServices();
        var shell = services.GetRequiredService<ShellViewModel>();
        shell.OpenPageAt(1);
        var form = shell.OpenForm(new("Name", "Save", []));
        var timesClosed = 0;
        form.Closed += (_, _) => timesClosed++;

        switch (way)
        {
            case "cancel": form.CancelCommand.Execute(null); break;
            case "same page": shell.OpenPageAt(1); break;
            case "other page": shell.CurrentPage = shell.MainPages[2]; break;
            case "search":
                shell.OpenSearchCommand.Execute(null);
                shell.RunSearchResultCommand.Execute(null);
                break;
            default: Assert.Same(shell.OpenForm(new("Other", "Save", [])), shell.Form); break;
        }

        Assert.Equal(1, timesClosed);
        Assert.Null(form.Result);
        Assert.NotSame(form, shell.Form);
    }

    [SupportedOSPlatform("windows")]
    private ServiceProvider CreateWindowServices(string wslConfig = "") =>
        new ServiceCollection().AddApplication().AddInfrastructure().AddPresentation()
            .AddSingleton<IDialogService>(_dialogs)
            .AddSingleton<IClipboard, FakeClipboard>()
            .AddSingleton<IAppHost, FakeAppHost>()
            .AddSingleton<IDistributionGateway>(_gateway)
            .AddSingleton<IDesktop>(_desktop)
            .AddSingleton<IVmMonitor>(_vm)
            .AddSingleton<IVmConfiguration>(new FakeVmConfiguration(wslConfig))
            .AddSingleton<ISettingsStore>(_settings)
            .AddSingleton<IUsageStore, FakeUsageStore>()
            .AddSingleton<IStartupRegistration, FakeStartup>()
            .AddSingleton<IReleaseFeed>(new FakeReleaseFeed(null))
            .AddSingleton<IAuditStore, FakeAuditStore>()
            .AddSingleton<IVersionFeed, NoVersions>()
            .AddSingleton<IWslVersion, NoVersions>()
            .AddSingleton<ITerminalHost>(_terminals)
            .BuildServiceProvider();

    private static void OpenEveryPage(ShellViewModel shell)
    {
        foreach (var page in shell.MainPages.Concat(shell.FooterPages))
        {
            shell.CurrentPage = page;
            page.Refresh();
            page.OnSampled(isWindowActive: false);
        }
    }

    [Fact]
    public async Task Live_page_reads_nothing_while_the_distribution_is_off()
    {
        await _session.RefreshAsync();
        var page = CreateCleanup();
        page.Open();
        page.OnSampled(isWindowActive: true);
        Assert.Empty(_gateway.Calls);
        Assert.Equal(Strings.NeedsRunning.With("Ubuntu"), page.EmptyState?.Title);
    }

    [Fact]
    public async Task Start_button_of_a_sleeping_page_reads_the_distribution()
    {
        await _session.RefreshAsync();
        var page = CreateCleanup();
        page.Open();
        Assert.Equal(Logo.Ubuntu, page.EmptyState?.Logo);
        await PressAsync(page.EmptyState?.Action);
        Assert.Null(page.EmptyState);
        Assert.NotEmpty(page.Rows);
    }

    [Fact]
    public async Task Search_without_results_can_be_cleared()
    {
        var page = await OpenDistributionsAsync();
        page.SearchText = "nothing like this";
        Assert.Equal(Glyphs.Search, page.EmptyState?.Glyph);
        Assert.Same(page.MainAction, page.HeaderMainAction);
        await PressAsync(page.EmptyState?.Action);
        Assert.Equal("", page.SearchText);
        Assert.Null(page.EmptyState);
    }

    [Fact]
    public async Task About_checks_for_a_new_version_and_never_claims_what_it_could_not_check()
    {
        var offline = CreateAbout(new(null));
        await PressAsync(offline.UpdateAction);
        Assert.Equal(Strings.UpdateCheckFailed, _notifier.Current?.Text);

        await PressAsync(CreateAbout(new(UpdateChecker.CurrentVersion)).UpdateAction);
        Assert.Equal(Strings.AppUpToDate, _notifier.Current?.Text);

        var about = CreateAbout(new(new Version(99, 0, 0)));
        await PressAsync(about.UpdateAction);
        Assert.Equal(Strings.UpdateToVersion.With(new Version(99, 0, 0)), about.UpdateAction.Label);
        await PressAsync(about.UpdateAction);
        Assert.Equal(ProductInfo.LatestRelease, _desktop.Addresses[^1]);
    }

    [Fact]
    public void Main_action_appears_once_when_the_empty_state_offers_it()
    {
        _settings.Current.Commands = [];
        var page = new CommandsViewModel(CreateCommands(), CreateRunner(), _audit, _dialogs, new FakeClipboard(), _notifier, TimeProvider.System);
        page.Refresh();
        Assert.Same(page.MainAction, page.EmptyState?.Action);
        Assert.Null(page.HeaderMainAction);
    }

    [Fact]
    public async Task About_page_opens_the_site_of_the_author()
    {
        await PressAsync(CreateAbout(new(null)).SiteLink);
        Assert.Equal([ProductInfo.AuthorSite], _desktop.Addresses);
    }

    [Fact]
    public async Task Cleaning_only_happens_after_the_confirmation()
    {
        TurnOn("Ubuntu");
        await _session.RefreshAsync();
        var page = CreateCleanup();
        page.Open();
        var clean = (CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)Row(page, "old/app").Actions.Single().Command;
        _dialogs.Accepts = false;
        await clean.ExecuteAsync(null);
        Assert.DoesNotContain("clean node_modules:old/app", _gateway.Calls);

        _dialogs.Accepts = true;
        await clean.ExecuteAsync(null);
        Assert.Contains("clean node_modules:old/app", _gateway.Calls);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task The_store_package_never_offers_what_needs_an_administrator(bool isStorePackage, bool canCompact)
    {
        TurnOn("Ubuntu");
        await _session.RefreshAsync();
        var page = CreateCleanup(isStorePackage ? Fakes.Store : Fakes.Classic);
        page.Open();
        Assert.Equal(canCompact, Row(page, Strings.VirtualDisk).Actions.Any(a => a.Label == Strings.Compact));
        Assert.Single(Row(page, "old/app").Actions);
    }

    [Fact]
    public async Task The_store_package_leaves_its_updates_to_the_store()
    {
        var feed = new FakeReleaseFeed(new Version(99, 0, 0));
        var checker = new UpdateChecker(feed, _settings, Fakes.Store, new FakeClock());
        await checker.OnSampledAsync();
        await checker.CheckAsync();
        Assert.Equal((0, null), (feed.Asked, checker.Available));

        var about = CreateAbout(feed, Fakes.Store);
        await PressAsync(about.UpdateAction);
        Assert.Equal((0, AppEdition.StoreUpdates), (feed.Asked, _desktop.Addresses[^1]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Start_with_windows_blocked_by_windows_leads_to_its_settings(bool isAccepted)
    {
        (_startup.IsBlocked, _dialogs.Accepts) = (true, isAccepted);
        var startup = new StartupSwitch(_startup, _desktop, _dialogs);
        Assert.False(startup.TrySet(true));
        Assert.False(startup.IsOn);
        Assert.Equal(isAccepted ? ["ms-settings:startupapps"] : [], _desktop.Addresses);

        _dialogs.Accepts = true;
        var page = await OpenDistributionsAsync();
        Run(Row(page, "Ubuntu"), Strings.StartItWithWindows);
        Assert.False(_settings.Current.GetPreferences("Ubuntu").StartsWithApp);
    }

    [Fact]
    public async Task Due_backup_waits_until_wsl_is_off()
    {
        TurnOn("Ubuntu");
        _settings.Current.Backup = new() { IsEnabled = true, Distributions = ["Ubuntu"], Folder = "backups" };
        var backups = new BackupService(_distributions, new FakeBackupFiles(), _settings, _audit, TimeProvider.System);
        new BackgroundJobs(_watcher, _audit, [new BackupScheduler(backups, _session, _watcher, _notifier, TimeProvider.System)]).Start();
        _watcher.Tick();
        Assert.DoesNotContain(_gateway.Calls, c => c.StartsWith("export"));

        _vm.Current = VmSample.Off;
        _watcher.Tick();
        await Task.Yield();
        Assert.Single(_gateway.Calls, c => c.StartsWith("export"));
        _watcher.Tick();
        Assert.Single(_gateway.Calls, c => c.StartsWith("export"));
    }

    [Fact]
    public async Task Due_backup_covers_every_chosen_distribution_and_one_failure_does_not_stop_the_others()
    {
        _settings.Current.Backup = new() { IsEnabled = true, Distributions = ["Gone", "Ubuntu", "Debian"], Folder = "backups" };
        var backups = new BackupService(_distributions, new FakeBackupFiles(), _settings, _audit, TimeProvider.System);
        var scheduler = new BackupScheduler(backups, _session, _watcher, _notifier, TimeProvider.System);
        List<string> announced = [];
        scheduler.Announced += (_, text) => announced.Add(text);
        await scheduler.OnSampledAsync();
        Assert.Equal(["Ubuntu", "Debian"], _gateway.Calls.Where(c => c.StartsWith("export")).Select(c => c.Split(' ')[1]));
        Assert.Equal(Strings.BackupNoDistribution.With("Gone"), Assert.Single(announced));
        Assert.Equal(["Gone"], backups.Due);
    }

    [Fact]
    public async Task Disk_only_grows_and_only_after_the_confirmation()
    {
        TurnOn("Debian");
        var page = await OpenDistributionsAsync();
        foreach (var size in new[] { "256", "100", "x", "999999" })
        {
            _dialogs.Answer = size;
            await RunAsync(Row(page, "Debian"), Strings.GrowDiskWithEllipsis);
        }

        (_dialogs.Answer, _dialogs.Accepts) = ("512", false);
        await RunAsync(Row(page, "Debian"), Strings.GrowDiskWithEllipsis);
        Assert.DoesNotContain("shutdown", _gateway.Calls);

        _dialogs.Accepts = true;
        await RunAsync(Row(page, "Debian"), Strings.GrowDiskWithEllipsis);
        Assert.Equal(["shutdown", "wait", "resize Debian 512"], _gateway.Calls.TakeLast(4).Where(c => c is not "running"));
    }

    [Theory]
    [InlineData("a.vhdx", true, "import in place New a.vhdx")]
    [InlineData("a.vhdx", false, "import New a.vhdx")]
    [InlineData("a.tar.gz", true, "import New a.tar.gz")]
    public async Task Only_a_virtual_disk_can_be_used_where_it_is(string file, bool toggle, string expected)
    {
        var page = await OpenDistributionsAsync();
        (_dialogs.Answer, _dialogs.Toggle) = ("New", toggle);
        await page.ImportAsync(file);
        Assert.Equal(file.EndsWith("vhdx"), _dialogs.LastForm!.Toggle is not null);
        Assert.Contains(expected, _gateway.Calls);
    }

    [Fact]
    public async Task Note_is_shown_searched_and_forgotten_with_the_distribution()
    {
        var page = await OpenDistributionsAsync();
        _dialogs.Answer = "client website";
        Run(Row(page, "Debian"), Strings.NoteWithEllipsis);
        Assert.StartsWith("client website", Row(page, "Debian").Description);
        page.SearchText = "website";
        Assert.Equal("Debian", Assert.Single(page.Rows).Name);

        _dialogs.Answer = "Debian";
        await RunAsync(Row(page, "Debian"), Strings.DeleteWithEllipsis);
        Assert.Empty(_settings.Current.Preferences);
    }

    [Fact]
    public async Task Chosen_distribution_starts_once_when_the_app_opens()
    {
        var page = await OpenDistributionsAsync();
        Run(Row(page, "Debian"), Strings.StartItWithWindows);
        Assert.True(_startup.IsEnabled);
        _settings.Current.GetPreferences("Gone").StartsWithApp = true;

        var starter = new DistributionStarter(_distributions, _settings, _notifier);
        await starter.OnSampledAsync();
        await starter.OnSampledAsync();
        Assert.Equal(["start Debian"], _gateway.Calls);

        Run(Row(page, "Debian"), Strings.StopStartingWithWindows);
        await new DistributionStarter(_distributions, _settings, _notifier).OnSampledAsync();
        Assert.Equal(["start Debian"], _gateway.Calls);
    }

    [Fact]
    public async Task Due_backup_does_not_stop_what_starts_with_the_app()
    {
        _gateway.StartDelay = new();
        _settings.Current.GetPreferences("Ubuntu").StartsWithApp = true;
        _settings.Current.Backup = new() { IsEnabled = true, Distributions = ["Ubuntu"], Folder = "backups" };
        var scheduler = new BackupScheduler(new(_distributions, new FakeBackupFiles(), _settings, _audit, TimeProvider.System), _session, _watcher, _notifier, TimeProvider.System);
        var starting = new DistributionStarter(_distributions, _settings, _notifier).OnSampledAsync();
        await scheduler.OnSampledAsync();
        _gateway.StartDelay.SetResult();
        await starting;
        Assert.DoesNotContain(_gateway.Calls, c => c.StartsWith("export"));
        Assert.False(_notifier.IsBusy);
    }

    [Fact]
    public async Task Options_of_wsl_keep_values_written_by_hand()
    {
        var configuration = new FakeVmConfiguration("[wsl2]\nnetworkingMode=bridged\n");
        var service = new ProfileService(configuration, _settings, _audit);
        var editor = new VmOptionsEditor(service, new(service, _watcher, _session, _dialogs, _notifier), _dialogs);
        _dialogs.Answers = ["bridged", Strings.ReclaimDefault];
        await editor.EditAsync();
        Assert.Equal("bridged", _dialogs.LastForm!.Fields[0].Value);
        Assert.Empty(configuration.Applied);

        (_dialogs.Answers, _dialogs.Toggle) = ([Strings.NetworkMirrored, Strings.ReclaimGradual], true);
        await editor.EditAsync();
        Assert.Equal([new("mirrored", "gradual", true)], configuration.Applied);
    }

    [Theory]
    [InlineData("99.0.0", true, 1)]
    [InlineData("0.9", true, 0)]
    [InlineData(null, true, 0)]
    [InlineData("99.0.0", false, 0)]
    public async Task New_version_is_announced_once(string? latest, bool isEnabled, int expected)
    {
        _settings.Current.NotifyNewVersion = isEnabled;
        var clock = new FakeClock();
        var feed = new FakeReleaseFeed(latest is null ? null : Version.Parse(latest));
        var announced = 0;
        for (var run = 0; run < 2; run++)
        {
            var checker = new UpdateChecker(feed, _settings, Fakes.Classic, clock);
            checker.Found += (_, _) => announced++;
            for (var hour = 0; hour < 30; hour++)
            {
                await checker.OnSampledAsync();
                clock.Now += TimeSpan.FromHours(1);
            }

            Assert.Equal(expected == 1, checker.Available is not null);
        }

        Assert.Equal(expected, announced);
        Assert.Equal(isEnabled ? 4 : 0, feed.Asked);
    }

    [Fact]
    public async Task Containers_of_wsl_are_only_asked_while_they_are_on()
    {
        await _session.RefreshAsync();
        var gateway = new FakeContainers();
        var list = new Distrodeck.Presentation.Home.ContainerListViewModel(gateway, _session, _watcher, CreateRunner(), _audit, _notifier, TimeProvider.System);
        await list.RefreshAsync();
        Assert.Equal((0, Strings.ContainersWhenOn), (gateway.Asked, list.EmptyState?.Title));

        _vm.Current = VmSample.Off with { ContainerMemoryBytes = 1 };
        _watcher.Tick();
        await list.RefreshIfOldAsync();
        Assert.Equal(["web"], list.Rows.Select(r => r.Name));

        TurnOn("Ubuntu");
        await _session.RefreshAsync();
        await list.RefreshIfOldAsync();
        Assert.Equal((2, Strings.DockerUnavailable.With("Ubuntu")), (gateway.Asked, list.EmptyState?.Title));
    }

    [Fact]
    public async Task Template_adds_missing_aliases_and_never_changes_existing_ones()
    {
        var workspace = new EmptyWorkspaceGateway { File = AliasFile.Parse("alias a='mine'\n") };
        var step = await CreateTemplates(workspace).ApplyAsync("Ubuntu", new([new("a", "other"), new("b", "new")], ["git", "x; rm -rf /"]));
        Assert.Equal(["a:mine", "b:new"], workspace.File.Aliases.Select(a => $"{a.Name}:{a.Command}"));
        Assert.Contains("for p in git;", step!.Text);
        Assert.Equal(CommandTarget.Root, step.Target);
    }

    private TemplateService CreateTemplates(IWorkspaceGateway? gateway = null)
    {
        gateway ??= new EmptyWorkspaceGateway();
        return new(gateway, new(gateway, _settings, _audit, TimeProvider.System), new Infrastructure.Settings.JsonTemplateFiles(), _settings, _audit);
    }

    private CleanupViewModel CreateCleanup(AppEdition? edition = null) => new(_maintenance, _distributions, _dialogs, _session, _audit, edition ?? Fakes.Classic, _notifier, TimeProvider.System);

    private CommandService CreateCommands() => new([_launcher, new FakeLauncher(CommandTarget.Root), new FakeLauncher(CommandTarget.Windows)], _settings);

    private AboutViewModel CreateAbout(FakeReleaseFeed feed, AppEdition? edition = null)
    {
        edition ??= Fakes.Classic;
        var checker = new UpdateChecker(feed, _settings, edition, TimeProvider.System);
        var jobs = new ToolJobs(CreatePanel(), new(new EmptyWorkspaceGateway(), _settings, _audit, TimeProvider.System), _audit, _notifier);
        return new(_desktop, _notifier, checker, new(checker, new NoInstaller(), new FakeAppHost(), _desktop, _dialogs, jobs, _audit, _notifier), edition);
    }

    private TerminalPanelViewModel CreatePanel() =>
        new(_terminals, new FakeTerminalLooks(), CreateCommands(), _session, _settings, _desktop, _dialogs, new FakeClipboard(), new FakeTextFiles(), _notifier);

    private CommandRunner CreateRunner() => new(CreateCommands(), _session, CreatePanel(), _audit, _settings, _notifier);

    private void TurnOn(string distribution)
    {
        _vm.Current = new(true, 0, 1, DateTime.Now);
        _gateway.Running.Add(distribution);
        _watcher.Tick();
    }

    private async Task<DistributionsViewModel> OpenDistributionsAsync()
    {
        await _session.RefreshAsync();
        var page = new DistributionsViewModel(_distributions, CreateTemplates(), new(_settings, new(_startup, _desktop, _dialogs), _dialogs), _session, _desktop, _dialogs, CreatePanel(), _notifier, TimeProvider.System);
        page.Refresh();
        return page;
    }

    private static RowViewModel Row(ListPageViewModel page, string name) => page.Rows.Single(r => r.Name == name);

    private static async Task PressAsync(ActionViewModel? action)
    {
        Assert.NotNull(action);
        if (action.Command is CommunityToolkit.Mvvm.Input.IAsyncRelayCommand slow) await slow.ExecuteAsync(null);
        else action.Command.Execute(null);
    }

    private static void Run(RowViewModel row, string label) => row.MoreActions.Single(a => a.Label == label).Command.Execute(null);

    private static Task RunAsync(RowViewModel row, string label) =>
        ((CommunityToolkit.Mvvm.Input.IAsyncRelayCommand)row.MoreActions.Single(a => a.Label == label).Command).ExecuteAsync(null);

    internal sealed class FakeVm : IVmMonitor
    {
        public VmSample Current { get; set; } = VmSample.Off;
        public VmSample Sample() => Current;
    }

    internal sealed class FakeDialogs : IDialogService
    {
        public bool Accepts { get; set; } = true;
        public string Answer { get; set; } = "";
        public string[]? Answers { get; set; }
        public string? File { get; set; }
        public bool Toggle { get; set; }
        public int Asked { get; private set; }
        public FormRequest? LastForm { get; private set; }
        public string LastMessage { get; private set; } = "";

        public bool Confirm(string title, string message, string actionLabel)
        {
            Asked++;
            LastMessage = message;
            return Accepts;
        }

        public FormResult? ShowForm(FormRequest request)
        {
            LastForm = request;
            var result = new FormResult(Answers ?? [.. request.Fields.Select(_ => Answer)], Toggle);
            return request.Validate(result) is null ? result : null;
        }

        public string? PickFileToOpen(string filter) => File;
        public string? PickFileToSave(string filter, string suggestedName) => File;
        public string? PickFolder(string title) => File;
    }

    private sealed class FakeContainers : IContainerGateway
    {
        public int Asked { get; private set; }
        public Task<IReadOnlyList<Container>> GetContainersAsync(string distribution) { Asked++; throw new Application.Errors.WslException("down"); }
        public Task<IReadOnlyList<Container>> GetWslContainersAsync() { Asked++; return Task.FromResult<IReadOnlyList<Container>>([new("web", "running", "Up", "nginx", ContainerEngine.Wsl)]); }
        public Task<string?> FindStartAsync(string distribution, ContainerEngine engine, string container) => Task.FromResult<string?>(null);
        public Task StartAsync(string distribution, ContainerEngine engine, string container) => Task.CompletedTask;
        public Task StopAsync(string distribution, ContainerEngine engine, string container) => Task.CompletedTask;
    }

    private sealed class FakeVmConfiguration(string text) : IVmConfiguration
    {
        public List<VmOptions> Applied { get; } = [];
        public VmLimits ReadLimits() => VmLimits.Parse(text);
        public VmOptions ReadOptions() => WslConfigText.ReadOptions(text);
        public void Apply(VmProfile profile) { }
        public void Apply(VmOptions options) => Applied.Add(options);
    }

    private sealed class FakeUsageStore : IUsageStore
    {
        public IReadOnlyList<DailyUsage> Load() => [];
        public void Save(IReadOnlyList<DailyUsage> days) { }
    }

    private sealed class FakeReleaseFeed(Version? latest) : IReleaseFeed
    {
        public int Asked { get; private set; }
        public Task<AppRelease?> GetLatestAsync() { Asked++; return Task.FromResult(latest is null ? null : new AppRelease(latest)); }
    }

    private sealed class NoInstaller : IAppInstaller
    {
        public bool CanInstall => false;
        public Task<string> DownloadAsync(AppRelease release) => throw new NotSupportedException();
        public void Run(string setup) => throw new NotSupportedException();
    }

    private sealed class NoVersions : IVersionFeed, IWslVersion
    {
        public Task<string?> GetLatestAsync(VersionSource source) => Task.FromResult<string?>(null);
        public Task<string?> GetInstalledAsync() => Task.FromResult<string?>(null);
    }

    internal sealed class FakeStartup : IStartupRegistration
    {
        // As a package that the user turned off in Task Manager.
        public bool IsBlocked { get; set; }
        public bool IsEnabled { get; set => field = value && !IsBlocked; }
    }

    internal sealed class FakeClipboard : IClipboard
    {
        public bool TrySetText(string text) => true;
    }

    internal sealed class FakeDesktop : IDesktop
    {
        public void OpenTerminal(string distribution, string? directory = null, string? title = null) { }
        public Action<string> OnEditor { get; set; } = _ => { };
        public void OpenEditor(string distribution, string directory) => OnEditor(directory);
        public void OpenFolder(string distribution, string directory) { }
        public void EditVmConfiguration() { }
        public void OpenDataFolder() { }
        public List<string> Addresses { get; } = [];
        public void OpenUrl(string url) => Addresses.Add(url);
    }

    internal sealed class EmptyWorkspaceGateway : IWorkspaceGateway
    {
        public AliasFile File { get; init; } = AliasFile.Parse("");
        public Task<string> GetHomeAsync(string distribution) => Task.FromResult("/root");
        public Task<IReadOnlyList<Project>> GetProjectsAsync(string distribution, string folder) => Task.FromResult<IReadOnlyList<Project>>([]);
        public Task<IReadOnlyList<InstalledTool>> GetToolsAsync(string distribution) => Task.FromResult<IReadOnlyList<InstalledTool>>([]);
        public Task<IReadOnlyList<ShellAlias>> GetAllAliasesAsync(string distribution) => Task.FromResult<IReadOnlyList<ShellAlias>>([]);
        public Task<AliasFile> ReadAliasFileAsync(string distribution) => Task.FromResult(File);
        public Task WriteAliasFileAsync(string distribution, AliasFile file) => Task.CompletedTask;
    }
}
