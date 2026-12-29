namespace Distrodeck.Presentation.Pages;

internal sealed record LiveReading<T>(T Data, DateTimeOffset At, TimeSpan Duration);
