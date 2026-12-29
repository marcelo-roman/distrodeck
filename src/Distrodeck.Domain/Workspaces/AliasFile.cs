using System.Text;
using System.Text.RegularExpressions;

namespace Distrodeck.Domain.Workspaces;

public sealed record ShellAlias(string Name, string Command, string Description = "");

public enum AliasError { InvalidName, EmptyCommand, MultilineCommand }

public sealed partial class AliasFile
{
    private const string EscapedQuote = @"'\''";

    private readonly List<string> _otherLines = [];
    private readonly List<ShellAlias> _aliases = [];

    public IReadOnlyList<ShellAlias> Aliases => _aliases;

    public static AliasFile Parse(string text)
    {
        var file = new AliasFile();
        foreach (var line in text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0))
        {
            var match = AliasLine().Match(line);
            if (match.Success)
                file._aliases.Add(new(match.Groups["name"].Value, match.Groups["command"].Value.Replace(EscapedQuote, "'"), match.Groups["description"].Value.Trim()));
            else
                file._otherLines.Add(line);
        }

        return file;
    }

    public static AliasError? Validate(string name, string command)
    {
        if (!ValidName().IsMatch(name)) return AliasError.InvalidName;
        if (string.IsNullOrWhiteSpace(command)) return AliasError.EmptyCommand;
        return command.AsSpan().ContainsAny('\n', '\r') ? AliasError.MultilineCommand : null;
    }

    public void Set(ShellAlias alias, string? previousName = null)
    {
        if (Validate(alias.Name, alias.Command) is { } error) throw new ArgumentException(error.ToString(), nameof(alias));

        alias = alias with { Description = alias.Description.ReplaceLineEndings(" ").Trim() };
        var index = _aliases.FindIndex(a => a.Name == (previousName ?? alias.Name));
        if (index >= 0) _aliases[index] = alias;
        else _aliases.Add(alias);

        _aliases.RemoveAll(a => a.Name == alias.Name && !ReferenceEquals(a, alias));
    }

    public void Remove(string name) => _aliases.RemoveAll(a => a.Name == name);

    public string ToText()
    {
        var text = new StringBuilder();
        foreach (var line in _otherLines) text.Append(line).Append('\n');
        foreach (var alias in _aliases)
        {
            text.Append("alias ").Append(alias.Name).Append("='").Append(alias.Command.Replace("'", EscapedQuote)).Append('\'');
            if (alias.Description.Length > 0) text.Append(" # ").Append(alias.Description);
            text.Append('\n');
        }

        return text.ToString();
    }

    [GeneratedRegex(@"^alias (?<name>[A-Za-z0-9_.-]+)='(?<command>(?:[^']|'\\'')*)'(?:\s+#\s?(?<description>.*))?\s*$")]
    private static partial Regex AliasLine();

    [GeneratedRegex(@"^[A-Za-z0-9_.][A-Za-z0-9_.-]*\z")]
    private static partial Regex ValidName();
}
