using Distrodeck.Application.Audit;
using Distrodeck.Application.Backups;
using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Activity;
using Distrodeck.Domain.Maintenance;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Tests;

public class InsightsTests
{
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeClock _clock = new();
    private readonly FakeVm _vm = new();

    [Fact]
    public void Processes_count_for_the_innermost_project()
    {
        static RunningProcess Process(int id, string folder) => new(id, "node", "me", 100, 0.5, folder, "");
        var usage = ProjectUsage.Summarize(
            [Process(1, "/h/projects/a"), Process(2, "/h/projects/a/b/src"), Process(3, "/h/projects/a/b"), Process(4, "/h/projects/ab"), Process(5, "/")],
            new([new("a", ""), new("a/b", "main")], "/h/projects"));
        Assert.Equal(["a/b:2:200", "a:1:100"], usage.Select(u => $"{u.Project.Path}:{u.Processes.Count}:{u.MemoryBytes}"));
    }

    [Fact]
    public void Healthy_computer_has_no_problems_and_each_fault_is_found()
    {
        Dictionary<string, string> facts = new()
        {
            ["dns"] = "ok",
            ["epoch"] = $"{_clock.Now.ToUnixTimeSeconds()}",
            ["interop"] = "on",
            ["watches"] = "524288",
            ["disk"] = "6",
            ["mnt"] = "",
            ["systemd"] = "on",
            ["failed"] = " ",
            ["docker"] = "ok",
        };
        Assert.DoesNotContain(HealthRules.Evaluate(facts, _clock.Now, 100L << 30, new(8L << 30, 4)), f => !f.IsHealthy);

        facts = new() { ["epoch"] = "0", ["watches"] = "8192", ["disk"] = "99", ["mnt"] = "node ", ["systemd"] = "on", ["failed"] = "x.service", ["docker"] = "down" };
        var findings = HealthRules.Evaluate(facts, _clock.Now, 0, new(null, null));
        Assert.All(findings, f => Assert.False(f.IsHealthy));
        Assert.Equal(Enum.GetValues<HealthTopic>().Order(), findings.Select(f => f.Topic).Order());
        Assert.Equal([HealthTopic.Clock, HealthTopic.Interop, HealthTopic.Docker, HealthTopic.FileWatchers], findings.Where(f => f.CanRepair).Select(f => f.Topic).Order());
    }

    [Fact]
    public void Load_is_announced_once_after_a_full_history()
    {
        var watcher = new VmWatcher(_vm, new FixedLimits(), _settings, _clock);
        var warnings = 0;
        watcher.BusyDetected += (_, _) => warnings++;
        _vm.Current = new(true, 5, 1L << 30, default);
        Tick(watcher, VmWatcher.HistoryLength - 1);
        Assert.Equal(0, warnings);
        Tick(watcher, 60);
        Assert.Equal(1, warnings);
    }

    [Theory]
    [InlineData(4, 50, true)]
    [InlineData(4, 75, false)]
    [InlineData(1.9, 25, false)]
    public void Load_is_compared_with_the_processors_of_wsl_and_the_limit_of_the_user(double cores, int limit, bool isBusy)
    {
        _settings.Current.BusyPercent = limit;
        var watcher = new VmWatcher(_vm, new FixedLimits(8), _settings, _clock);
        var warnings = 0;
        watcher.BusyDetected += (_, _) => warnings++;
        _vm.Current = new(true, cores, 1L << 30, default);
        Tick(watcher, VmWatcher.HistoryLength);
        Assert.Equal((isBusy, isBusy ? 1 : 0), (watcher.IsBusy, warnings));
    }

    [Fact]
    public void Usage_separates_idle_time_and_ignores_the_time_asleep()
    {
        var watcher = new VmWatcher(_vm, new FixedLimits(), _settings, _clock);
        var recorder = new UsageRecorder(watcher, new FakeUsageStore(), _clock);
        new BackgroundJobs(watcher, new(new FakeAuditStore(), _settings, _clock), [recorder]).Start();
        _vm.Current = new(true, 0, 4L << 30, default);
        Tick(watcher, 1 + 720);
        _clock.Now += TimeSpan.FromHours(3);
        watcher.Tick();
        _vm.Current = VmSample.Off;
        Tick(watcher, 100);

        var today = recorder.GetLastDays(7)[^1];
        Assert.Equal(1, today.Hours, 0.01);
        Assert.Equal(50 / 60d, today.HoursIdle, 0.01);
        Assert.Equal(4 * 50 / 60d, today.IdleGigabyteHours, 0.05);
    }

    [Fact]
    public async Task Rotation_keeps_the_newest_and_never_touches_manual_files()
    {
        var files = new FakeBackupFiles { Files = { new("Ubuntu-2026-01-01.tar.gz", 1, default), new("Ubuntu-22-auto-20260101-000000.tar.gz", 1, default) } };
        var service = CreateBackups(files);
        service.Plan.Keep = 2;
        for (var i = 0; i < 4; i++)
        {
            _clock.Now += TimeSpan.FromDays(1);
            await service.RunAsync(Fakes.Distribution("Ubuntu"));
        }

        Assert.Equal(["Ubuntu-2026-01-01.tar.gz", "Ubuntu-22-auto-20260101-000000.tar.gz", "Ubuntu-auto-20261231-120000.tar.gz", "Ubuntu-auto-20270101-120000.tar.gz"], files.Files.Select(f => f.Path));
        Assert.Empty(service.Due);
    }

    [Fact]
    public async Task Damaged_backup_is_discarded_and_the_old_ones_stay()
    {
        var files = new FakeBackupFiles { IsDamaged = true, Files = { new("Ubuntu-auto-20260101-000000.tar.gz", 1, default) } };
        var service = CreateBackups(files);
        service.Plan.Keep = 1;
        await Assert.ThrowsAsync<DamagedBackupException>(() => service.RunAsync(Fakes.Distribution("Ubuntu")));
        Assert.Equal("Ubuntu-auto-20260101-000000.tar.gz", Assert.Single(files.Files).Path);
        Assert.Equal(["Ubuntu"], service.Due);
    }

    [Fact]
    public void Project_folder_is_quoted() =>
        Assert.Equal(@"cd '/h/it'\''s $(x)' && npm run dev", ProjectCommands.InDirectory("/h/it's $(x)", "npm run dev"));

    private BackupService CreateBackups(FakeBackupFiles files)
    {
        _settings.Current.Backup = new() { IsEnabled = true, Distributions = ["Ubuntu"] };
        List<string> calls = [];
        var audit = new AuditTrail(new FakeAuditStore(), _settings, _clock);
        return new(new(new FakeDistributionGateway(), new FakeDiskSpace(1000), new FakeVirtualDisk(calls), new FakeMaintenanceGateway(calls), _settings, audit, _clock), files, _settings, audit, _clock);
    }

    private void Tick(VmWatcher watcher, int count)
    {
        for (var i = 0; i < count; i++)
        {
            _clock.Now += VmWatcher.Interval;
            watcher.Tick();
        }
    }

    private sealed class FakeVm : IVmMonitor
    {
        public VmSample Current { get; set; } = VmSample.Off;
        public VmSample Sample() => Current;
    }

    private sealed class FakeUsageStore : IUsageStore
    {
        public IReadOnlyList<DailyUsage> Load() => [];
        public void Save(IReadOnlyList<DailyUsage> days) { }
    }
}
