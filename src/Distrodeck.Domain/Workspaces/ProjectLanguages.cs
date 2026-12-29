namespace Distrodeck.Domain.Workspaces;

public static class ProjectLanguages
{
    private const string LanguagePrefix = "lang:";

    // What a file in the root of the project tells, for the projects without files in Git.
    private static readonly (string Hint, string Name)[] ByFile =
    [
        ("dotnet", ".NET"), ("go", "Go"), ("node", "Node.js"), ("python", "Python"), ("cargo", "Rust"), ("java", "Java"), ("php", "PHP"), ("ruby", "Ruby"),
        ("dart", "Dart"), ("swift", "Swift"), ("terraform", "Terraform"),
    ];

    private static readonly Dictionary<string, string> Names = new()
    {
        ["typescript"] = "TypeScript",
        ["javascript"] = "JavaScript",
        ["vue"] = "Vue.js",
        ["dotnet"] = ".NET",
        ["go"] = "Go",
        ["python"] = "Python",
        ["rust"] = "Rust",
        ["java"] = "Java",
        ["kotlin"] = "Kotlin",
        ["php"] = "PHP",
        ["ruby"] = "Ruby",
        ["dart"] = "Dart",
        ["swift"] = "Swift",
        ["c"] = "C",
        ["cpp"] = "C++",
        ["terraform"] = "Terraform",
        ["shell"] = "Shell",
        ["powershell"] = "PowerShell",
        ["html"] = "HTML",
        ["css"] = "CSS",
    };

    public static IReadOnlyList<string> FromHints(IReadOnlyCollection<string> hints)
    {
        List<string> written = [.. hints.Where(h => h.StartsWith(LanguagePrefix, StringComparison.Ordinal)).Select(h => Names.GetValueOrDefault(h[LanguagePrefix.Length..])).OfType<string>()];
        return written.Count > 0 ? written : [.. ByFile.Where(k => hints.Contains(k.Hint)).Select(k => k.Name)];
    }
}
