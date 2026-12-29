using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Common;

public sealed class FrequencyChoices(params int[] days)
{
    public IReadOnlyList<string> Labels { get; } = [.. days.Select(d => Strings.EveryDays.With(d))];

    public string LabelOf(int everyDays) => Labels[Math.Max(0, Array.IndexOf(days, everyDays))];

    public int DaysOf(string label) => days[Labels.ToList().IndexOf(label)];
}
