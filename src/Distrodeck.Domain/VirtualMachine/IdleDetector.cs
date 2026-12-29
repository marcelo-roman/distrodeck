namespace Distrodeck.Domain.VirtualMachine;

public sealed class IdleDetector(TimeSpan repeatInterval, double busyCores = 0.25)
{
    private DateTime? _idleSince;
    private DateTime? _notifiedAt;

    public TimeSpan? IdleFor(DateTime now) => now - _idleSince;

    public bool Observe(DateTime now, VmSample sample, TimeSpan limit)
    {
        if (!sample.IsRunning || sample.Cores >= busyCores)
        {
            _idleSince = null;
            _notifiedAt = null;
            return false;
        }

        _idleSince ??= now;
        if (now - _idleSince < limit || now - _notifiedAt < repeatInterval) return false;
        _notifiedAt = now;
        return true;
    }
}
