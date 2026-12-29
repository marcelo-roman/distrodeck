using System.Text.Json;
using Distrodeck.Application.Terminals;
using Distrodeck.Infrastructure.Desktop;
using Distrodeck.Infrastructure.Settings;

namespace Distrodeck.Tests;

public sealed class WindowsTerminalTests : IDisposable
{
    private const string Stable = "Microsoft.WindowsTerminal_8wekyb3d8bbwe";
    private const string Preview = "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe";
    private const string Factory = """
        {
          // Comments are allowed.
          "theme": "dark", "copyOnSelect": false, "wordDelimiters": " /",
          "profiles": [ { "guid": "{1}", "name": "PowerShell", "historySize": 1 } ],
          "schemes": [
            { "name": "Campbell", "background": "#0C0C0C", "foreground": "#CCCCCC", "red": "#C50F1F" },
            { "name": "One Half Light", "background": "#FAFAFA", "foreground": "#383A42", "red": "#E45649", "cursorColor": "#4F525D" },
          ],
          "themes": [ { "name": "light", "window": { "applicationTheme": "light" } } ],
        }
        """;
    private const string AddedByWsl = """
        {
          "profiles": [
            { "updates": "{9}", "hidden": true },
            { "guid": "{5}", "name": "Fedora", "colorScheme": "Fedora", "cursorShape": "filledBox", "font": { "face": "Ubuntu Sans Mono", "size": 15 } }
          ],
          "schemes": [ { "name": "Fedora", "background": "#112233", "red": "#010203" } ]
        }
        """;

    private readonly string _root = Directory.CreateTempSubdirectory("distrodeck-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Fact]
    public void Profile_wins_over_defaults_and_defaults_win_over_what_the_distribution_added()
    {
        var look = Find("Fedora", """
            { "profiles": {
                "defaults": { "font": { "face": "Hack Nerd Font", "size": 9 }, "padding": "4, 6" },
                "list": [ { "guid": "{5}", "name": "Fedora", "font": { "size": 12 }, "historySize": 20000 } ] } }
            """, AddedByWsl);
        Assert.Equal(("Hack Nerd Font", 16, 20000), (look.FontFace, look.FontPixels, look.HistoryLines));
        Assert.Equal(new TerminalPadding(4, 6, 4, 6), look.Padding);
        Assert.Equal(("filledBox", "#112233", "#010203"), (look.CursorShape, look.Background, look.Colors["red"]));
    }

    [Fact]
    public void Distribution_without_a_saved_profile_uses_what_it_added()
    {
        var look = Find("Fedora", "{}", AddedByWsl);
        Assert.Equal(("Ubuntu Sans Mono", 20, "#112233"), (look.FontFace, look.FontPixels, look.Background));
    }

    [Fact]
    public void Profile_renamed_by_the_person_is_still_found() =>
        Assert.Equal("Iosevka", Find("Fedora", """{ "profiles": { "list": [ { "guid": "{5}", "name": "Work", "font": { "face": "Iosevka" } } ] } }""", AddedByWsl).FontFace);

    [Fact]
    public void Hidden_profile_with_the_same_name_does_not_win() =>
        Assert.Equal("Second", Find("Arch", """
            { "profiles": { "list": [ { "name": "Arch", "hidden": true, "fontFace": "First" }, { "name": "Arch", "fontFace": "Second" } ] } }
            """).FontFace);

    [Fact]
    public void Old_format_is_understood()
    {
        var look = Find("Arch", """{ "copyOnSelect": true, "profiles": [ { "name": "Arch", "fontFace": "Consolas", "fontSize": 9, "fontWeight": "semi-bold", "padding": 3 } ] }""");
        Assert.Equal(("Consolas", 12, 600, true), (look.FontFace, look.FontPixels, look.FontWeight, look.CopiesOnSelect));
        Assert.Equal(new TerminalPadding(3, 3, 3, 3), look.Padding);
    }

    [Theory]
    [InlineData("\"dark\"", false, "#0C0C0C")]
    [InlineData("\"light\"", true, "#FAFAFA")]
    [InlineData("\"system\"", false, "#FAFAFA")]
    [InlineData("\"system\"", true, "#0C0C0C")]
    [InlineData("\"Mine\"", true, "#FAFAFA")]
    [InlineData("{ \"dark\": \"light\", \"light\": \"dark\" }", true, "#FAFAFA")]
    public void Colors_follow_the_theme(string theme, bool isWindowsDark, string background) => Assert.Equal(background, Find("Arch", $$"""
        {
          "theme": {{theme}}, "themes": [ { "name": "Mine", "window": { "applicationTheme": "light" } } ],
          "profiles": { "defaults": { "colorScheme": { "dark": "Campbell", "light": "One Half Light" } } }
        }
        """, isWindowsDark: isWindowsDark).Background);

    [Fact]
    public void Colors_of_the_profile_win_over_the_scheme_and_broken_ones_are_ignored()
    {
        var look = Find("Arch", """{ "profiles": { "defaults": { "colorScheme": "Unknown", "background": "#123", "foreground": "red; }" } } }""");
        Assert.Equal(("#123", "#CCCCCC", "#C50F1F"), (look.Background, look.Colors["foreground"], look.Colors["red"]));
        Assert.Equal("#ffffff", look.Colors["selectionBackground"]);
    }

    [Theory]
    [InlineData("bright", true, false)]
    [InlineData("bold", false, true)]
    [InlineData("all", true, true)]
    [InlineData("none", false, false)]
    public void Bold_text_follows_the_profile(string style, bool isBright, bool isThick)
    {
        var look = Find("Arch", $$"""{ "profiles": { "defaults": { "intenseTextStyle": "{{style}}", "cursorBlinking": false } } }""");
        Assert.Equal((isBright, isThick, false), (look.BoldIsBright, look.BoldIsThick, look.CursorBlinks));
    }

    [Theory]
    [InlineData("Packages", Stable, "LocalState")]
    [InlineData("Packages", Preview, "LocalState")]
    [InlineData("Microsoft", "Windows Terminal", "")]
    public void Every_kind_of_installation_is_found(string parent, string name, string folder)
    {
        Write(Path.Combine(parent, name, folder, "settings.json"), """{ "profiles": { "defaults": { "font": { "face": "Found" } } } }""");
        Write(Path.Combine("program", "defaults.json"), Factory);
        var look = CreateFiles().Read(isWindowsDark: true).FindLook("Arch");
        Assert.Equal(("Found", "#C50F1F"), (look.FontFace, look.Colors["red"]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("{ broken")]
    [InlineData("[]")]
    [InlineData("""{ "profiles": { "list": 3, "defaults": [] }, "schemes": "none", "theme": 1 }""")]
    public void Missing_or_broken_settings_give_the_standard_look(string? settings)
    {
        if (settings is not null) Write(Path.Combine("Packages", Stable, "LocalState", "settings.json"), settings);
        Assert.Equivalent(new TerminalLook(), CreateFiles().Read(isWindowsDark: true).FindLook("Arch"));
    }

    [Fact]
    public void Programs_add_profiles_for_everyone_and_for_the_person()
    {
        Write(Path.Combine("Microsoft", "Windows Terminal", "Fragments", "Microsoft.WSL", "fedora.json"), AddedByWsl);
        Write(Path.Combine("shared", "Microsoft", "Windows Terminal", "Fragments", "Font", "font.json"), """{ "profiles": [ { "updates": "{5}", "font": { "face": "Company Mono" } } ] }""");
        var look = CreateFiles().Read(isWindowsDark: true).FindLook("Fedora");
        Assert.Equal(("Company Mono", "#112233"), (look.FontFace, look.Background));
    }

    [Theory]
    [InlineData(14, 10_000, 0, 0)]
    [InlineData(18, 50_000, 18, 50_000)]
    public void Only_sizes_that_the_person_chose_are_kept(int oldSize, int oldLines, int size, int lines)
    {
        Write("settings.json", $$"""{ "terminalFontSize": {{oldSize}}, "terminalHistoryLines": {{oldLines}} }""");
        var store = new JsonSettingsStore(_root);
        Assert.Equal((size, lines), (store.Current.TerminalTextSize, store.Current.TerminalLinesKept));
        store.Save();
        Assert.DoesNotContain("terminalFontSize", File.ReadAllText(Path.Combine(_root, "settings.json")));
    }

    private static TerminalLook Find(string distribution, string settings, string fragment = "{}", bool isWindowsDark = true) =>
        new WindowsTerminalSettings(Parse(settings), Parse(Factory), [Parse(fragment)], isWindowsDark).FindLook(distribution);

    private static JsonElement Parse(string json) =>
        JsonDocument.Parse(json, new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }).RootElement;

    private WindowsTerminalFiles CreateFiles() =>
        new(_root, Path.Combine(_root, "shared"), _ => Path.Combine(_root, "program"), () => Path.Combine(_root, "program", "wt.exe"));

    private void Write(string file, string content)
    {
        var path = Path.Combine(_root, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
    }
}
