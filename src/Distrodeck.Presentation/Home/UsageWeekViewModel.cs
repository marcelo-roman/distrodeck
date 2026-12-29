using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Home;

public sealed record UsageDay(string Label, double InUse, double Idle, double Maximum, string Description)
{
    public string Total => InUse + Idle >= 0.05 ? $"{InUse + Idle:0.#}" : "";
}

public sealed record UsageWeekViewModel(IReadOnlyList<UsageDay> Days, string Summary)
{
    private const int DayCount = 7;
    private const double ShortestScale = 4;

    public string Title { get; } = Strings.UsageTitle.With(DayCount);

    public static UsageWeekViewModel From(UsageRecorder recorder)
    {
        var days = recorder.GetLastDays(DayCount);
        var maximum = Math.Max(ShortestScale, days.Max(d => d.Hours));
        return new([.. days.Select(d => BuildDay(d, maximum))], Summarize(days));
    }

    public bool LooksLike(UsageWeekViewModel other) =>
        Summary == other.Summary && Days.Select(d => d.Description).SequenceEqual(other.Days.Select(d => d.Description));

    private static UsageDay BuildDay(DailyUsage d, double maximum) =>
        new(d.Day.ToString("ddd"), d.HoursInUse, d.HoursIdle, maximum, Strings.UsageDay.With(d.Day, Hours(d.HoursInUse), Hours(d.HoursIdle)));

    private static string Summarize(IReadOnlyList<DailyUsage> days)
    {
        var (total, idle) = (days.Sum(d => d.Hours), days.Sum(d => d.HoursIdle));
        if (total < 0.1) return Strings.UsageCollecting;
        return idle < 0.1 ? Strings.UsageAllUsed.With(Hours(total)) : Strings.UsageSummary.With(Hours(total), Hours(idle), days.Sum(d => d.IdleGigabyteHours) / idle);
    }

    private static string Hours(double hours) => TimeSpan.FromHours(hours).ToShortText();
}
