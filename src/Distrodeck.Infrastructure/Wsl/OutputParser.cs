using System.Text;
using System.Text.RegularExpressions;
using Distrodeck.Domain.Distributions;
using Distrodeck.Domain.Tools;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Infrastructure.Wsl;

internal static partial class OutputParser
{
    public static IEnumerable<string> Lines(string text) =>
        text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0);

    public static IReadOnlyList<string> Names(string output) => [.. Lines(output).Select(l => l.Trim())];

    public static IReadOnlyList<InstalledTool> Tools(string output) =>
        [.. Lines(output).Select(l => l.Split('\t')).Where(p => p.Length == 5 && p[0].Length > 0)
            .Select(p => new InstalledTool(p[0], p[1].Trim(), p[2], p[3].Trim()) { Path = p[4].Trim() })
            .DistinctBy(t => (t.Name, t.Origin))
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)];

    public static IReadOnlyList<PackageUpdate> PackageUpdates(string output) =>
        [.. Lines(output).Select(l => l.Split('\t')).Where(p => p.Length == 3 && p[0].Length > 0)
            .Select(p => new PackageUpdate(p[0], p[1].Trim(), p[2].Trim()))
            .DistinctBy(p => p.Name).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)];

    public static IReadOnlyList<Project> Projects(string output) =>
        [.. Lines(output).Select(l => l.Split('\t')).Where(p => p.Length >= 2 && p[0].Length > 0)
            .Select(p => ReadProject(p[0], p[1], p.ElementAtOrDefault(2) ?? "", p.ElementAtOrDefault(3))).DistinctBy(p => p.Path)
            .OrderBy(p => p.Path, StringComparer.OrdinalIgnoreCase)];

    private static Project ReadProject(string path, string branch, string hints, string? lastUse)
    {
        var words = hints.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var commands = ProjectCommands.FromHints(words);
        return new(path, branch, commands.Count > 0 ? commands : null)
        {
            Languages = ProjectLanguages.FromHints(words),
            LastUsedAt = long.TryParse(lastUse, out var seconds) ? DateTimeOffset.FromUnixTimeSeconds(seconds) : null,
        };
    }

    public static IReadOnlyList<OnlineDistribution> OnlineCatalog(string output) =>
        [.. Lines(output).SkipWhile(l => !CatalogHeader().IsMatch(l)).Skip(1).Select(l => CatalogRow().Match(l)).Where(m => m.Success)
            .Select(m => new OnlineDistribution(m.Groups[1].Value, m.Groups[2].Value.Trim()))];

    public static IReadOnlyList<ShellAlias> AliasListing(string output) =>
        [.. Lines(output).Select(l => (Line: l, Separator: l.IndexOf('='))).Where(x => x.Separator > 0)
            .Select(x => new ShellAlias(x.Line[..x.Separator].Trim('\''), Unquote(x.Line[(x.Separator + 1)..])))];

    private static string Unquote(string value)
    {
        var text = new StringBuilder();
        for (var i = 0; i < value.Length;) i = AppendNext(text, value, i);
        return text.ToString();
    }

    private static int AppendNext(StringBuilder text, string value, int start)
    {
        if (IsEscape(value, start))
        {
            text.Append(value[start + 1]);
            return start + 2;
        }

        if (value[start] == '\'') return AppendQuoted(text, value, start + 1, hasEscapes: false);
        if (value[start] == '"' && value.IndexOf('"', start + 1) is > 0 and var end)
        {
            text.Append(value, start + 1, end - start - 1);
            return end + 1;
        }

        if (value.AsSpan(start).StartsWith("$'")) return AppendQuoted(text, value, start + 2, hasEscapes: true);
        text.Append(value[start]);
        return start + 1;
    }

    private static int AppendQuoted(StringBuilder text, string value, int start, bool hasEscapes)
    {
        var i = start;
        for (; i < value.Length && value[i] != '\''; i++)
        {
            if (!hasEscapes || !IsEscape(value, i))
            {
                text.Append(value[i]);
                continue;
            }

            i++;
            text.Append(value[i] is 'n' or 't' ? ' ' : value[i]);
        }

        return i + 1;
    }

    private static bool IsEscape(string value, int index) => value[index] == '\\' && index + 1 < value.Length;

    [GeneratedRegex(@"^\s*NAME\s{2,}")]
    private static partial Regex CatalogHeader();

    [GeneratedRegex(@"^[\s*]*(\S+)\s{2,}(\S.*)$")]
    private static partial Regex CatalogRow();
}
