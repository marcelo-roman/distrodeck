using System.Text.RegularExpressions;

namespace Distrodeck.Domain.Workspaces;

public static partial class PackageName
{
    public static bool IsValid(string name) => Pattern().IsMatch(name);

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9+._-]*\z")]
    private static partial Regex Pattern();
}
