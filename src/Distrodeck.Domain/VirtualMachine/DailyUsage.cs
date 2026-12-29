namespace Distrodeck.Domain.VirtualMachine;

public sealed record DailyUsage(DateOnly Day, double HoursInUse = 0, double HoursIdle = 0, double IdleGigabyteHours = 0)
{
    public double Hours => HoursInUse + HoursIdle;

    public DailyUsage Add(TimeSpan time, bool isIdle, double gigabytes) => isIdle
        ? this with { HoursIdle = HoursIdle + time.TotalHours, IdleGigabyteHours = IdleGigabyteHours + time.TotalHours * gigabytes }
        : this with { HoursInUse = HoursInUse + time.TotalHours };
}
