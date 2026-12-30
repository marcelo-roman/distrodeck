using System.Text.RegularExpressions;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Domain.Distributions;

public enum DistributionNameError { InvalidCharacters, AlreadyExists }

public sealed partial record Distribution(
    string Name, int WslVersion, bool IsDefault, bool IsRunning, string OperatingSystem, string DiskPath, long DiskBytes, string? IconPath = null)
{
    private const string Podman = "Podman";

    private static readonly (string Prefix, string Owner)[] KnownOwners =
        [("docker-desktop", "Docker Desktop"), ("rancher-desktop", "Rancher Desktop"), ("podman-", Podman)];

    public string? ManagedBy => KnownOwners.FirstOrDefault(o => Name.StartsWith(o.Prefix, StringComparison.OrdinalIgnoreCase)).Owner;

    public bool CanModify => ManagedBy is null;

    // The containers of the other distributions may be running in this one.
    public bool Shares(ContainerEngine engine) => engine is ContainerEngine.Podman ? ManagedBy == Podman : ManagedBy is not null;

    public static DistributionNameError? ValidateName(string name, IEnumerable<string> existingNames)
    {
        if (!ValidName().IsMatch(name)) return DistributionNameError.InvalidCharacters;
        return existingNames.Contains(name, StringComparer.OrdinalIgnoreCase) ? DistributionNameError.AlreadyExists : null;
    }

    public static string FormatOperatingSystem(string? flavor, string? version) =>
        string.IsNullOrWhiteSpace(flavor) ? "" : $"{char.ToUpperInvariant(flavor[0])}{flavor[1..]} {version}".Trim();

    [GeneratedRegex(@"^[A-Za-z0-9][A-Za-z0-9._-]{0,63}\z")]
    private static partial Regex ValidName();
}
