using Distrodeck.Application.Commands;
using Distrodeck.Application.Distributions;
using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Distributions;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Tests;

public class ApplicationTests
{
    private readonly FakeSettingsStore _settings = new();

    [Fact]
    public async Task Wsl_is_not_asked_what_is_running_while_it_is_off()
    {
        var gateway = new FakeDistributionGateway(Fakes.Distribution("Ubuntu"), Fakes.Distribution("Debian")) { Running = { "Debian" } };
        var service = CreateService(gateway);
        Assert.All(await service.GetAllAsync(isVmRunning: false), d => Assert.False(d.IsRunning));
        Assert.Empty(gateway.Calls);
        Assert.Equal(["Debian"], (await service.GetAllAsync(isVmRunning: true)).Where(d => d.IsRunning).Select(d => d.Name));
    }

    [Fact]
    public async Task Archive_export_only_stops_its_own_distribution()
    {
        var gateway = new FakeDistributionGateway();
        var service = CreateService(gateway);
        await service.ExportAsync(Fakes.Distribution("Ubuntu"), "a.tar.gz");
        Assert.Equal(["stop Ubuntu", "export Ubuntu a.tar.gz"], gateway.Calls);
    }

    [Fact]
    public async Task Clone_only_stops_its_own_distribution_and_keeps_the_user()
    {
        var gateway = new FakeDistributionGateway(Fakes.Distribution("Ubuntu"));
        await CreateService(gateway).CloneAsync(Fakes.Distribution("Ubuntu"), "Copy");
        Assert.Equal(["stop Ubuntu", "clone Ubuntu Copy", "default user Copy ana"], gateway.Calls);
    }

    [Fact]
    public async Task Clone_that_cannot_work_stops_nothing()
    {
        var gateway = new FakeDistributionGateway(Fakes.Distribution("Ubuntu"));
        await Assert.ThrowsAsync<ArgumentException>(() => CreateService(gateway).CloneAsync(Fakes.Distribution("Ubuntu"), "ubuntu"));
        await Assert.ThrowsAsync<NotEnoughSpaceException>(() => CreateService(gateway, freeBytes: 499).CloneAsync(Fakes.Distribution("Ubuntu"), "Copy"));
        await Assert.ThrowsAsync<ManagedDistributionException>(() => CreateService(gateway).CloneAsync(Fakes.Distribution("docker-desktop"), "Copy"));
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task New_distribution_opens_with_the_chosen_user()
    {
        var gateway = new FakeDistributionGateway();
        await CreateService(gateway).CreateAsync(new("Debian", "work", "ana", "secret"));
        Assert.Equal(["install Debian work", "user work ana", "default user work ana"], gateway.Calls);
    }

    [Fact]
    public async Task Restart_starts_again_what_was_stopped()
    {
        var gateway = new FakeDistributionGateway();
        var service = CreateService(gateway);
        await service.RestartAsync(Fakes.Distribution("Ubuntu"));
        await service.RestartWslAsync("Ubuntu");
        Assert.Equal(["stop Ubuntu", "start Ubuntu", "shutdown", "start Ubuntu"], gateway.Calls);
    }

    [Theory]
    [InlineData("ana", true)]
    [InlineData("_a-1", true)]
    [InlineData("Ana", false)]
    [InlineData("1ana", false)]
    [InlineData("ana:0", false)]
    [InlineData("ana\n", false)]
    [InlineData("", false)]
    public void Linux_user_name_is_checked(string user, bool isValid) => Assert.Equal(isValid, NewDistribution.IsValidUser(user));

    [Fact]
    public async Task Virtual_disk_operations_shut_wsl_down_first()
    {
        var gateway = new FakeDistributionGateway();
        var service = CreateService(gateway);
        await service.ExportAsync(Fakes.Distribution("Ubuntu"), "a.vhdx");
        await service.MoveAsync(Fakes.Distribution("Ubuntu"), @"D:\wsl");
        await service.CompactAsync(Fakes.Distribution("Ubuntu"));
        Assert.Equal(["shutdown", "wait", "export Ubuntu a.vhdx", "shutdown", "wait", @"move Ubuntu D:\wsl", "trim Ubuntu", "shutdown", "wait", "compact"], gateway.Calls);
    }

    [Fact]
    public async Task Nothing_is_stopped_when_there_is_no_room()
    {
        var gateway = new FakeDistributionGateway();
        var service = CreateService(gateway, freeBytes: 99);
        await Assert.ThrowsAsync<NotEnoughSpaceException>(() => service.ExportAsync(Fakes.Distribution("Ubuntu"), "a.vhdx"));
        await Assert.ThrowsAsync<NotEnoughSpaceException>(() => service.MoveAsync(Fakes.Distribution("Ubuntu"), @"D:\wsl"));
        Assert.Empty(gateway.Calls);
        await service.MoveAsync(Fakes.Distribution("Ubuntu"), @"C:\other");
    }

    [Fact]
    public async Task Disk_never_shrinks()
    {
        var gateway = new FakeDistributionGateway();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => CreateService(gateway).GrowDiskAsync(Fakes.Distribution("Ubuntu"), 256));
        Assert.Equal(["capacity Ubuntu"], gateway.Calls);
        await CreateService(gateway).GrowDiskAsync(Fakes.Distribution("Ubuntu"), 257);
        Assert.Equal(["shutdown", "wait", "resize Ubuntu 257"], gateway.Calls.TakeLast(3));
    }

    [Fact]
    public async Task Distributions_of_other_programs_are_protected()
    {
        var gateway = new FakeDistributionGateway();
        var service = CreateService(gateway);
        var docker = Fakes.Distribution("docker-desktop");
        await Assert.ThrowsAsync<ManagedDistributionException>(() => service.DeleteAsync(docker));
        await Assert.ThrowsAsync<ManagedDistributionException>(() => service.ExportAsync(docker, "a.tar"));
        await Assert.ThrowsAsync<ManagedDistributionException>(() => service.MoveAsync(docker, @"D:\x"));
        await Assert.ThrowsAsync<ManagedDistributionException>(() => service.SetDefaultAsync(docker));
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task Deleting_also_forgets_the_saved_workspace()
    {
        _settings.Current.GetWorkspace("Ubuntu");
        await CreateService(new()).DeleteAsync(Fakes.Distribution("Ubuntu"));
        Assert.Empty(_settings.Current.Workspaces);
        Assert.Equal(1, _settings.Saves);
    }

    [Fact]
    public async Task Command_goes_to_the_launcher_of_its_target()
    {
        var linux = new FakeLauncher(CommandTarget.Linux);
        var windows = new FakeLauncher(CommandTarget.Windows);
        var service = new CommandService([linux, windows], _settings);
        await service.LaunchAsync(new("ls"), "a", "Ubuntu");
        await service.LaunchAsync(new("dir", CommandTarget.Windows), "b", "Ubuntu");
        Assert.Equal(["Ubuntu: ls"], linux.Launched);
        Assert.Equal(["Ubuntu: dir"], windows.Launched);
    }

    [Fact]
    public void Editing_a_command_keeps_its_position()
    {
        var service = new CommandService([], _settings);
        var (first, second) = (new SavedCommand("a", "1"), new SavedCommand("b", "2"));
        service.Save(first);
        service.Save(second);
        service.Save(first with { Text = "3" }, first);
        Assert.Equal(["3", "2"], service.Commands.Select(c => c.Text));
    }

    [Fact]
    public void Watcher_limits_history_and_respects_the_notification_setting()
    {
        var watcher = new VmWatcher(new IdleMonitor(), new FixedLimits(), _settings, TimeProvider.System);
        _settings.Current.IdleMinutes = 0;
        var notifications = 0;
        watcher.IdleDetected += (_, _) => notifications++;
        for (var i = 0; i < VmWatcher.HistoryLength + 5; i++) watcher.Tick();
        Assert.Equal(VmWatcher.HistoryLength, watcher.History.Count);
        Assert.Equal(1, notifications);
    }

    private DistributionService CreateService(FakeDistributionGateway gateway, long freeBytes = 1000) =>
        new(gateway, new FakeDiskSpace(freeBytes), new FakeVirtualDisk(gateway.Calls), new FakeMaintenanceGateway(gateway.Calls), _settings, new(new FakeAuditStore(), _settings, TimeProvider.System), TimeProvider.System);

    private sealed class IdleMonitor : IVmMonitor
    {
        public VmSample Sample() => new(true, 0, 1, default);
    }
}
