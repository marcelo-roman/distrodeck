using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Audit;
using Distrodeck.Domain.VirtualMachine;

namespace Distrodeck.Application.Audit;

public sealed class WslObserver(VmWatcher watcher, AuditTrail trail) : IBackgroundJob
{
    private VmSample? _previous;

    public Task OnSampledAsync()
    {
        var (previous, current) = (_previous, watcher.Current);
        _previous = current;
        if (previous is not { } before || before.StartedAt == current.StartedAt || trail.IsShutdownExpected) return Task.CompletedTask;
        if (before.IsRunning) trail.Observe(AuditAction.WslStopped);
        if (current.IsRunning) trail.Observe(AuditAction.WslStarted);
        return Task.CompletedTask;
    }
}
