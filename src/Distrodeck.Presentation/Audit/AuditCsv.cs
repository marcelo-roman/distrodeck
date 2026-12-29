using System.Globalization;
using System.Text;
using Distrodeck.Domain.Audit;
using Distrodeck.Presentation.Resources;

namespace Distrodeck.Presentation.Audit;

public static class AuditCsv
{
    public static string Write(IEnumerable<AuditEntry> entries)
    {
        var text = new StringBuilder();
        AddLine(text, [Strings.When, Strings.AuditEvent, Strings.Result, Strings.Origin, Strings.DurationInSeconds, Strings.Details, Strings.Error]);
        foreach (var e in entries)
        {
            AddLine(text,
            [
                e.At.ToString("yyyy-MM-dd HH:mm:ss zzz", CultureInfo.InvariantCulture), AuditTexts.Describe(e), AuditTexts.Describe(e.Outcome), AuditTexts.Describe(e.Origin),
                e.Seconds.ToString(CultureInfo.CurrentCulture), e.Detail, e.Error,
            ]);
        }

        return text.ToString();
    }

    private static void AddLine(StringBuilder text, IEnumerable<string> cells) =>
        text.AppendJoin(CultureInfo.CurrentCulture.TextInfo.ListSeparator, cells.Select(Escape)).Append("\r\n");

    // A cell that starts with one of these would run as a formula in Excel.
    private static string Escape(string cell)
    {
        var safe = cell.Length > 0 && "=+-@\t\r".Contains(cell[0]) ? "'" + cell : cell;
        return $"\"{safe.Replace("\"", "\"\"")}\"";
    }
}
