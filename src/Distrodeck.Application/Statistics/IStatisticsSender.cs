namespace Distrodeck.Application.Statistics;

public interface IStatisticsSender
{
    // False in every build that has no key, such as the ones made from the source code.
    bool IsAvailable { get; }

    // False when it is worth trying again later.
    Task<bool> SendAsync(IReadOnlyList<StatisticsEvent> events);
}
