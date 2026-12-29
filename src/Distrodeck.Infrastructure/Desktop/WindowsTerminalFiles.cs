using System.Text.Json;

namespace Distrodeck.Infrastructure.Desktop;

// Finds the files of the Windows Terminal that is installed: stable, Preview, Canary or the one without a package.
internal sealed class WindowsTerminalFiles(string localAppData, string programData, Func<string, string?> findPackage, Func<string> findProgram)
{
    private static readonly string[] Families =
    [
        "Microsoft.WindowsTerminal_8wekyb3d8bbwe",
        "Microsoft.WindowsTerminalPreview_8wekyb3d8bbwe",
        "Microsoft.WindowsTerminalCanary_8wekyb3d8bbwe",
    ];

    private static readonly JsonDocumentOptions WithComments = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    private string SharedFolder => Path.Combine(localAppData, "Microsoft", "Windows Terminal");

    public WindowsTerminalSettings Read(bool isWindowsDark)
    {
        var (settings, factory) = Installations().FirstOrDefault(i => File.Exists(i.Settings));
        factory ??= Installations().Select(i => i.Factory).FirstOrDefault(File.Exists);
        return new(ReadJson(settings), ReadJson(factory), ReadFragments(), isWindowsDark);
    }

    private IEnumerable<(string Settings, string? Factory)> Installations() => Families
        .Select(family => (Path.Combine(localAppData, "Packages", family, "LocalState", "settings.json"), FindFactory(findPackage(family))))
        .Append((Path.Combine(SharedFolder, "settings.json"), FindFactory(Path.GetDirectoryName(findProgram()))));

    private static string? FindFactory(string? folder) => string.IsNullOrEmpty(folder) ? null : Path.Combine(folder, "defaults.json");

    // Programs add profiles and colors here. WSL adds one for each distribution.
    private List<JsonElement> ReadFragments() =>
    [
        .. new[] { SharedFolder, Path.Combine(programData, "Microsoft", "Windows Terminal") }
            .Select(folder => Path.Combine(folder, "Fragments"))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.EnumerateFiles(folder, "*.json", SearchOption.AllDirectories))
            .Order(StringComparer.Ordinal)
            .Select(ReadJson),
    ];

    private static JsonElement ReadJson(string? file)
    {
        try
        {
            if (!File.Exists(file)) return default;
            using var document = JsonDocument.Parse(File.ReadAllText(file), WithComments);
            return document.RootElement.Clone();
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return default;
        }
    }
}
