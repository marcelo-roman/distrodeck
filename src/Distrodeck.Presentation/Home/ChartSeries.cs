namespace Distrodeck.Presentation.Home;

public sealed record ChartSeries(IReadOnlyList<double> Values, double Maximum, int Capacity);
