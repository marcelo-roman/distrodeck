namespace Distrodeck.Application.Statistics;

public sealed record StatisticsEvent(DateTimeOffset At, string Session, string Name, IReadOnlyDictionary<string, string> Details);
