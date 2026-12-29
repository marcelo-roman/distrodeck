namespace Distrodeck.Domain.VirtualMachine;

internal sealed class IniText
{
    private readonly List<string> _lines;
    private readonly string _newLine;
    private readonly string _ending;

    public IniText(string text)
    {
        _newLine = text.Length == 0 || text.Contains("\r\n") ? "\r\n" : "\n";
        _ending = text.Length == 0 || text.EndsWith('\n') ? _newLine : "";
        _lines = [.. text.ReplaceLineEndings("\n").TrimEnd('\n').Split('\n')];
        if (_lines is [""]) _lines.Clear();
    }

    public string? Get(string section, string key)
    {
        if (FindKey(section, key) is not { } index) return null;
        var value = _lines[index][(_lines[index].IndexOf('=') + 1)..].Split('#')[0].Trim();
        return value.Length == 0 ? null : value;
    }

    public void Set(string section, string key, string? value)
    {
        var index = FindKey(section, key);
        if (value is null)
        {
            if (index is { } found) _lines.RemoveAt(found);
            return;
        }

        if (index is { } existing) _lines[existing] = $"{key}={value}";
        else _lines.Insert(FindOrAddSection(section) + 1, $"{key}={value}");
    }

    public override string ToString() => _lines.Count == 0 ? "" : string.Join(_newLine, _lines) + _ending;

    private int? FindKey(string section, string key)
    {
        var start = FindSection(section);
        if (start < 0) return null;
        for (var i = start + 1; i < _lines.Count && !_lines[i].TrimStart().StartsWith('['); i++)
        {
            if (_lines[i].Split('=') is [var name, _, ..] && name.Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return i;
        }

        return null;
    }

    private int FindOrAddSection(string section)
    {
        var index = FindSection(section);
        if (index >= 0) return index;
        _lines.Add($"[{section}]");
        return _lines.Count - 1;
    }

    private int FindSection(string section) => _lines.FindIndex(l => l.Split('#')[0].Trim().Equals($"[{section}]", StringComparison.OrdinalIgnoreCase));
}
