using System.Globalization;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Common;

public static class Formatting
{
    private const double BytesPerGigabyte = 1L << 30;

    public static string With(this string format, params object?[] values) => string.Format(CultureInfo.CurrentCulture, format, values);

    public static string ToGigabytes(this long bytes) => $"{(bytes / BytesPerGigabyte).ToString("0.#", CultureInfo.CurrentCulture)} GB";

    public static string ToSize(this long bytes) => bytes switch
    {
        0 => "0 KB",
        < 1L << 20 => $"{(bytes + 1023) >> 10} KB",
        < 1L << 30 => $"{bytes >> 20} MB",
        _ => bytes.ToGigabytes(),
    };

    public static string ToShortText(this TimeSpan time) => time.TotalHours >= 1
        ? Strings.HoursAndMinutes.With((int)time.TotalHours, time.Minutes)
        : Strings.Minutes.With((int)time.TotalMinutes);

    public static string ToRelativeText(this DateTimeOffset time, DateTimeOffset now)
    {
        var local = time.ToOffset(now.Offset);
        var days = (now.Date - local.Date).Days;
        return days switch
        {
            <= 0 => Strings.TodayAt.With(local),
            1 => Strings.YesterdayAt.With(local),
            < 7 => Strings.DaysAgo.With(days),
            _ => local.ToString("d", CultureInfo.CurrentCulture),
        };
    }

    public static string ToDuration(this double seconds) => seconds switch
    {
        < 60 => $"{seconds.ToString("0.#", CultureInfo.CurrentCulture)} s",
        _ => TimeSpan.FromSeconds(seconds) is var time && time.TotalHours >= 1 ? time.ToShortText() : $"{time.Minutes} min {time.Seconds} s",
    };

    public static bool Matches(string query, params ReadOnlySpan<string?> texts)
    {
        foreach (var word in query.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var found = false;
            foreach (var text in texts) found |= text?.Contains(word, StringComparison.CurrentCultureIgnoreCase) == true;
            if (!found) return false;
        }

        return true;
    }
}
