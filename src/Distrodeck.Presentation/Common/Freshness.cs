namespace Distrodeck.Presentation.Common;

public sealed class Freshness(TimeProvider clock)
{
    private DateTimeOffset? _readAt;

    public void Mark() => _readAt = clock.GetUtcNow();

    public void Expire() => _readAt = null;

    public bool IsOlderThan(TimeSpan age) => _readAt is not { } readAt || clock.GetUtcNow() - readAt >= age;
}
