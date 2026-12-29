namespace Distrodeck.Domain.Workspaces;

public static class ProjectLanguages
{
    private static readonly (string Hint, string Name)[] Known =
    [
        ("dotnet", ".NET"), ("go", "Go"), ("node", "Node.js"), ("python", "Python"), ("cargo", "Rust"), ("java", "Java"), ("php", "PHP"), ("ruby", "Ruby"), ("terraform", "Terraform"),
    ];

    public static IReadOnlyList<string> FromHints(IReadOnlyCollection<string> hints) => [.. Known.Where(k => hints.Contains(k.Hint)).Select(k => k.Name)];
}
