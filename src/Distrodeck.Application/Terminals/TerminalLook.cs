namespace Distrodeck.Application.Terminals;

public readonly record struct TerminalPadding(double Left, double Top, double Right, double Bottom);

// The values used where a profile says nothing are the ones Windows Terminal documents.
public sealed record TerminalLook
{
    public const double PixelsPerPoint = 96.0 / 72;

    public string FontFace { get; init; } = "Cascadia Mono";
    public double FontPixels { get; init; } = 12 * PixelsPerPoint;
    public int FontWeight { get; init; } = 400;
    public string? CellWidth { get; init; }
    public string? CellHeight { get; init; }
    public TerminalPadding Padding { get; init; } = new(8, 8, 8, 8);

    public string CursorShape { get; init; } = "bar";
    public bool CursorBlinks { get; init; } = true;
    public bool BoldIsBright { get; init; } = true;
    public bool BoldIsThick { get; init; }

    public int HistoryLines { get; init; } = 9001;
    public bool CopiesOnSelect { get; init; }
    public string? WordDelimiters { get; init; }

    // By the names that Windows Terminal gives them.
    public IReadOnlyDictionary<string, string> Colors { get; init; } = DefaultColors;

    public string Background => Colors["background"];

    // Without Windows Terminal there is nothing to follow.
    public static IReadOnlyDictionary<string, string> DefaultColors { get; } = new Dictionary<string, string>
    {
        ["foreground"] = "#d6d6d6",
        ["background"] = "#0c0c0c",
        ["cursorColor"] = "#ffffff",
        ["selectionBackground"] = "#3b6ea5",
        ["black"] = "#0c0c0c",
        ["red"] = "#e0565b",
        ["green"] = "#3fb950",
        ["yellow"] = "#d2a53a",
        ["blue"] = "#4c9be8",
        ["purple"] = "#b77fe0",
        ["cyan"] = "#3bb5c4",
        ["white"] = "#cccccc",
        ["brightBlack"] = "#8b949e",
        ["brightRed"] = "#ff7b80",
        ["brightGreen"] = "#6fdd8b",
        ["brightYellow"] = "#f2cc60",
        ["brightBlue"] = "#79c0ff",
        ["brightPurple"] = "#d2a8ff",
        ["brightCyan"] = "#76e3ea",
        ["brightWhite"] = "#ffffff",
    };
}
