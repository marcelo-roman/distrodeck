using System.Globalization;
using System.Text.RegularExpressions;

namespace Distrodeck.Domain.Tools;

public static partial class ToolVersion
{
    public static Version? Parse(string text)
    {
        var numbers = Numbers().Match(text).Value.Split('.').Where(n => n.Length is > 0 and < 10).Select(n => int.Parse(n, CultureInfo.InvariantCulture)).ToList();
        return numbers.Count == 0 ? null : new(numbers[0], numbers.ElementAtOrDefault(1), numbers.ElementAtOrDefault(2));
    }

    public static bool IsNewer(string candidate, string current) => Parse(candidate) is { } next && Parse(current) is { } now && next > now;

    public static bool IsMajorJump(string candidate, string current) => Parse(candidate) is { } next && Parse(current) is { } now && next.Major > now.Major;

    [GeneratedRegex(@"\d+(\.\d+)*")]
    private static partial Regex Numbers();
}
