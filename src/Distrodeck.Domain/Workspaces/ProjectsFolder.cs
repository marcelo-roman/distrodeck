using System.Text.RegularExpressions;

namespace Distrodeck.Domain.Workspaces;

public static partial class ProjectsFolder
{
    public const string Default = "~/projects";

    public static string Normalize(string text) => text.Trim().TrimEnd('/');

    // Refuses the home folder and everything above it: the cleanup offers to delete dependencies of idle projects,
    // and there it would find those of installed programs.
    public static bool IsValid(string folder, string home)
    {
        if (!Pattern().IsMatch(folder) || folder.Split('/').Any(part => part is "." or "..")) return false;
        if (home.Length == 0) return folder.StartsWith("~/", StringComparison.Ordinal);
        return !$"{home}/".StartsWith(Resolve(folder, home) + "/", StringComparison.Ordinal);
    }

    public static string Resolve(string folder, string home) => folder.StartsWith("~/", StringComparison.Ordinal) ? $"{home}/{folder[2..]}" : folder;

    [GeneratedRegex(@"^(~|/[^/\x00-\x1f]+)(/[^/\x00-\x1f]+)+\z")]
    private static partial Regex Pattern();
}
