using System.Text.RegularExpressions;

namespace Distrodeck.Domain.Workspaces;

public static partial class ProjectCommands
{
    private const string ScriptPrefix = "script:", RunnerPrefix = "runner:";

    public static IReadOnlyList<string> FromHints(IReadOnlyCollection<string> hints)
    {
        var runner = hints.FirstOrDefault(h => h.StartsWith(RunnerPrefix, StringComparison.Ordinal))?[RunnerPrefix.Length..] ?? "npm";
        return [.. hints.SelectMany(hint => FromHint(hint, runner))];
    }

    private static string[] FromHint(string hint, string runner) => hint switch
    {
        "compose" => ["docker compose up -d", "docker compose down"],
        "dotnet" => ["dotnet build", "dotnet test"],
        "go" => ["go build ./...", "go test ./..."],
        "cargo" => ["cargo build", "cargo test"],
        "make" => ["make"],
        _ => FromScript(hint, runner),
    };

    private static string[] FromScript(string hint, string runner)
    {
        if (!hint.StartsWith(ScriptPrefix, StringComparison.Ordinal)) return [];
        var script = hint[ScriptPrefix.Length..];
        return SafeName().IsMatch(script) ? [$"{runner} run {script}"] : [];
    }

    public static string InDirectory(string directory, string command) => $"cd '{directory.Replace("'", @"'\''")}' && {command}";

    [GeneratedRegex(@"^[A-Za-z0-9:_.-]+\z")]
    private static partial Regex SafeName();
}
