using System.Text.Json;
using System.Text.RegularExpressions;
using Distrodeck.Application.Terminals;

namespace Distrodeck.Infrastructure.Desktop;

// Resolves a profile like Windows Terminal does: the profile, the defaults of the person, what programs added, and then the factory values.
internal sealed partial class WindowsTerminalSettings(JsonElement user, JsonElement factory, IReadOnlyList<JsonElement> fragments, bool isWindowsDark)
{
    private const string FactoryScheme = "Campbell";
    private const string White = "#ffffff";

    private static readonly Dictionary<string, int> Weights = new()
    {
        ["thin"] = 100,
        ["extra-light"] = 200,
        ["light"] = 300,
        ["semi-light"] = 350,
        ["normal"] = 400,
        ["medium"] = 500,
        ["semi-bold"] = 600,
        ["bold"] = 700,
        ["extra-bold"] = 800,
        ["black"] = 900,
        ["extra-black"] = 950,
    };

    private static readonly string[] ColorsOfProfile = ["foreground", "background", "cursorColor", "selectionBackground"];

    public TerminalLook FindLook(string distribution)
    {
        var layers = FindLayers(distribution);
        var standard = new TerminalLook();
        var boldStyle = ReadText(Find(layers, "intenseTextStyle")) ?? "bright";
        return new()
        {
            FontFace = ReadText(FindFont(layers, "face", "fontFace")) ?? standard.FontFace,
            FontPixels = ReadNumber(FindFont(layers, "size", "fontSize")) * TerminalLook.PixelsPerPoint ?? standard.FontPixels,
            FontWeight = ReadWeight(FindFont(layers, "weight", "fontWeight")) ?? standard.FontWeight,
            CellWidth = ReadText(FindFont(layers, "cellWidth")),
            CellHeight = ReadText(FindFont(layers, "cellHeight")),
            Padding = ReadPadding(Find(layers, "padding")) ?? standard.Padding,
            CursorShape = ReadText(Find(layers, "cursorShape")) ?? standard.CursorShape,
            CursorBlinks = Find(layers, "cursorBlinking")?.ValueKind is not JsonValueKind.False,
            BoldIsBright = boldStyle is "bright" or "all",
            BoldIsThick = boldStyle is "bold" or "all",
            HistoryLines = (int?)ReadNumber(Find(layers, "historySize")) ?? standard.HistoryLines,
            CopiesOnSelect = Find([user, factory], "copyOnSelect")?.ValueKind is JsonValueKind.True,
            WordDelimiters = ReadText(Find([user, factory], "wordDelimiters")),
            Colors = FindColors(layers),
        };
    }

    private List<JsonElement> FindLayers(string distribution)
    {
        var added = fragments.SelectMany(f => List(f, "profiles")).ToList();
        var profiles = Get(user, "profiles") is { ValueKind: JsonValueKind.Object } grouped ? List(grouped, "list") : List(user, "profiles");
        var own = profiles.Where(IsNamed).OrderBy(p => Get(p, "hidden")?.ValueKind is JsonValueKind.True).FirstOrDefault();
        var id = ReadText(Get(own, "guid")) ?? added.Where(IsNamed).Select(p => ReadText(Get(p, "guid"))).FirstOrDefault(guid => guid is not null);
        if (own.ValueKind is JsonValueKind.Undefined) own = profiles.FirstOrDefault(p => Has(p, "guid")); // renamed by the person

        return
        [
            own,
            Get(Get(user, "profiles") ?? default, "defaults") ?? default,
            .. added.Where(p => Has(p, "updates")),
            .. added.Where(p => Has(p, "guid") || IsNamed(p)),
        ];

        bool IsNamed(JsonElement profile) => string.Equals(ReadText(Get(profile, "name")), distribution, StringComparison.OrdinalIgnoreCase);
        bool Has(JsonElement profile, string key) => id is not null && string.Equals(ReadText(Get(profile, key)), id, StringComparison.OrdinalIgnoreCase);
    }

    private Dictionary<string, string> FindColors(IReadOnlyList<JsonElement> layers)
    {
        var colors = new Dictionary<string, string>(TerminalLook.DefaultColors);
        if (FindScheme(layers) is { ValueKind: JsonValueKind.Object } scheme)
        {
            (colors["cursorColor"], colors["selectionBackground"]) = (White, White);
            foreach (var name in TerminalLook.DefaultColors.Keys) Take(name, Get(scheme, name));
        }

        foreach (var name in ColorsOfProfile) Take(name, Find(layers, name));
        return colors;

        void Take(string name, JsonElement? value)
        {
            if (ReadText(value) is { } color && Color().IsMatch(color)) colors[name] = color;
        }
    }

    private JsonElement FindScheme(IReadOnlyList<JsonElement> layers)
    {
        var mode = IsDark() ? "dark" : "light";
        var chosen = layers.Select(l => Get(l, "colorScheme") is { ValueKind: JsonValueKind.Object } pair ? ReadText(Get(pair, mode)) : ReadText(Get(l, "colorScheme"))).FirstOrDefault(name => name is not null);
        var schemes = List(user, "schemes").Concat(fragments.SelectMany(f => List(f, "schemes"))).Concat(List(factory, "schemes")).ToList();
        var found = schemes.FirstOrDefault(s => ReadText(Get(s, "name")) == chosen);
        return found.ValueKind is JsonValueKind.Object ? found : schemes.FirstOrDefault(s => ReadText(Get(s, "name")) == FactoryScheme);
    }

    private bool IsDark()
    {
        var theme = Find([user, factory], "theme");
        var name = theme is { ValueKind: JsonValueKind.Object } pair ? ReadText(Get(pair, isWindowsDark ? "dark" : "light")) : ReadText(theme);
        var custom = List(user, "themes").Concat(List(factory, "themes")).FirstOrDefault(t => ReadText(Get(t, "name")) == name);
        return (ReadText(Get(Get(custom, "window") ?? default, "applicationTheme")) ?? name) switch
        {
            "dark" => true,
            "light" => false,
            _ => isWindowsDark,
        };
    }

    // Old profiles have the font outside the "font" group.
    private static JsonElement? FindFont(IEnumerable<JsonElement> layers, string name, string? oldName = null) => layers
        .Select(layer => Get(layer, "font") is { } font ? Get(font, name) : oldName is null ? null : Get(layer, oldName))
        .FirstOrDefault(value => value is not null);

    private static JsonElement? Find(IEnumerable<JsonElement> layers, string name) => layers.Select(l => Get(l, name)).FirstOrDefault(value => value is not null);

    private static JsonElement? Get(JsonElement element, string name) =>
        element.ValueKind is JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind is not JsonValueKind.Null ? value : null;

    private static IEnumerable<JsonElement> List(JsonElement element, string name) =>
        Get(element, name) is { ValueKind: JsonValueKind.Array } list ? list.EnumerateArray() : [];

    private static string? ReadText(JsonElement? value) => value is { ValueKind: JsonValueKind.String } text ? text.GetString() : null;

    private static double? ReadNumber(JsonElement? value) => value is { ValueKind: JsonValueKind.Number } number ? number.GetDouble() : null;

    private static int? ReadWeight(JsonElement? value) =>
        (int?)ReadNumber(value) ?? (ReadText(value) is { } name && Weights.TryGetValue(name, out var weight) ? weight : null);

    private static TerminalPadding? ReadPadding(JsonElement? value)
    {
        if (ReadNumber(value) is { } all) return new(all, all, all, all);
        var sides = (ReadText(value) ?? "").Split(',').Select(side => double.TryParse(side, System.Globalization.CultureInfo.InvariantCulture, out var size) ? size : 0).ToArray();
        return sides switch
        {
            _ when ReadText(value) is null => null,
            [var same] => new(same, same, same, same),
            [var horizontal, var vertical] => new(horizontal, vertical, horizontal, vertical),
            [var left, var top, var right, var bottom] => new(left, top, right, bottom),
            _ => null,
        };
    }

    [GeneratedRegex("^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")]
    private static partial Regex Color();
}
