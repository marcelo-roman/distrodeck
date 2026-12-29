using Distrodeck.Application.Desktop;

namespace Distrodeck.Infrastructure.Desktop;

internal sealed record TerminalProgram(TerminalApp App, string Name, string Folder, string File)
{
    private static readonly TerminalProgram[] All =
    [
        new(TerminalApp.WindowsTerminal, "Windows Terminal", "", "wt.exe"),
        new(TerminalApp.WindowsTerminalWindow, "Windows Terminal", "", "wt.exe"),
        new(TerminalApp.WezTerm, "WezTerm", "WezTerm", "wezterm-gui.exe"),
        new(TerminalApp.Alacritty, "Alacritty", "Alacritty", "alacritty.exe"),
        new(TerminalApp.ConsoleHost, "conhost.exe", "", "conhost.exe"),
    ];

    public static TerminalProgram Of(TerminalApp app) => All.First(t => t.App == app);

    public string[] Run(string title, string? profile, IEnumerable<string> command) => App switch
    {
        TerminalApp.WindowsTerminal => ["-w", "0", .. NewTab(title, profile), .. command],
        TerminalApp.WindowsTerminalWindow => ["-w", "-1", .. NewTab(title, profile), .. command],
        TerminalApp.WezTerm => ["start", "--", .. command],
        TerminalApp.Alacritty => ["--title", title, "-e", .. command],
        _ => [.. command],
    };

    // Windows Terminal splits its arguments on ";".
    private static string[] NewTab(string title, string? profile) =>
        ["new-tab", "--title", title.Replace(';', ','), .. profile is null ? Array.Empty<string>() : ["-p", profile]];
}
