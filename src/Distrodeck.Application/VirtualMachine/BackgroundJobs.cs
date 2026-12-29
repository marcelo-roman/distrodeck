using Distrodeck.Application.Audit;

namespace Distrodeck.Application.VirtualMachine;

public sealed class BackgroundJobs(VmWatcher watcher, AuditTrail audit, IEnumerable<IBackgroundJob> jobs)
{
    private readonly IBackgroundJob[] _jobs = [.. jobs];
    private bool _isStarted;

    public void Start()
    {
        if (_isStarted) return;
        _isStarted = true;
        watcher.Sampled += (_, _) => RunAll();
    }

    private void RunAll()
    {
        using var automatic = audit.AsAutomatic();
        foreach (var job in _jobs) _ = job.OnSampledAsync();
    }
}
