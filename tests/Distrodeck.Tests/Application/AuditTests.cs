using Distrodeck.Application.Audit;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Tests;

public sealed class AuditTests
{
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeAuditStore _store = new();
    private readonly FakeClock _clock = new();
    private readonly AuditTrail _audit;

    public AuditTests() => _audit = new(_store, _settings, _clock);

    [Fact]
    public async Task Failure_is_recorded_and_still_reaches_the_caller()
    {
        await Assert.ThrowsAsync<IOException>(() => _audit.TrackAsync(AuditAction.DistributionDeleted, "Ubuntu", () => throw new IOException("busy")));
        var entry = Assert.Single(_audit.Entries);
        Assert.Equal((AuditAction.DistributionDeleted, "Ubuntu", AuditOutcome.Failed, "busy"), (entry.Action, entry.Target, entry.Outcome, entry.Error));
    }

    [Fact]
    public async Task Steps_of_an_action_are_not_recorded_apart()
    {
        await _audit.TrackAsync(AuditAction.WslRestarted, "", () => _audit.TrackAsync(AuditAction.WslShutDown, "", () => Task.CompletedTask));
        await _audit.TrackAsync(AuditAction.DistributionStarted, "Ubuntu", () => Task.CompletedTask);
        Assert.Equal([AuditAction.DistributionStarted, AuditAction.WslRestarted], _audit.Entries.Select(e => e.Action));
    }

    [Fact]
    public async Task Origin_and_duration_are_recorded()
    {
        using (_audit.AsAutomatic()) await _audit.TrackAsync(AuditAction.BackupMade, "Ubuntu", () => Task.CompletedTask);
        await _audit.TrackAsync(AuditAction.BackupMade, "Debian", () => Task.CompletedTask);
        Assert.Equal([AuditOrigin.User, AuditOrigin.Automatic], _audit.Entries.Select(e => e.Origin));
        Assert.All(_audit.Entries, e => Assert.InRange(e.Seconds, 0, 5));
    }

    [Fact]
    public void Ending_twice_records_once()
    {
        var pending = _audit.Begin(AuditAction.CommandRun, "top");
        pending.End(AuditOutcome.Stopped);
        pending.End(AuditOutcome.Succeeded);
        Assert.Equal(AuditOutcome.Stopped, Assert.Single(_audit.Entries).Outcome);
    }

    [Fact]
    public void Old_entries_are_dropped_when_the_history_is_opened()
    {
        _store.Entries.AddRange([new(_clock.Now.AddDays(-91), AuditAction.WslStarted), new(_clock.Now.AddDays(-89), AuditAction.WslStopped)]);
        Assert.Equal(AuditAction.WslStopped, Assert.Single(new AuditTrail(_store, _settings, _clock).Entries).Action);
        Assert.Single(_store.Entries);
    }

    [Fact]
    public void Clearing_leaves_a_trace()
    {
        _audit.Observe(AuditAction.WslStarted);
        _audit.Clear();
        Assert.Equal(AuditAction.HistoryCleared, Assert.Single(_store.Entries).Action);
    }

    [Fact]
    public async Task Wsl_turned_off_by_another_program_is_observed_and_by_the_app_is_not()
    {
        var vm = new PresentationTests.FakeVm();
        var watcher = new VmWatcher(vm, new FixedLimits(), _settings, _clock);
        var observer = new WslObserver(watcher, _audit);

        async Task TickAsync(VmSample sample)
        {
            vm.Current = sample;
            watcher.Tick();
            await observer.OnSampledAsync();
        }

        var on = new VmSample(true, 0, 1, _clock.Now.DateTime);
        await TickAsync(on);
        Assert.Empty(_audit.Entries);

        await TickAsync(VmSample.Off);
        Assert.Equal((AuditAction.WslStopped, AuditOrigin.Observed), (_audit.Entries[0].Action, _audit.Entries[0].Origin));

        await TickAsync(on);
        _audit.ExpectShutdown();
        await TickAsync(VmSample.Off);
        Assert.Equal([AuditAction.WslStarted, AuditAction.WslStopped], _audit.Entries.Select(e => e.Action));
    }
}
