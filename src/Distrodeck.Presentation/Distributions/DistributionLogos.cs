using System.Text.RegularExpressions;
using Distrodeck.Domain.Distributions;
using Distrodeck.Presentation.Common;

namespace Distrodeck.Presentation.Distributions;

public static class DistributionLogos
{
    private static readonly (string Word, Logo Logo)[] Known =
    [
        ("ubuntu", Logo.Ubuntu), ("debian", Logo.Debian), ("fedora", Logo.Fedora), ("arch", Logo.Arch),
        ("kali", Logo.Kali), ("opensuse", Logo.OpenSuse), ("suse", Logo.Suse), ("alma", Logo.AlmaLinux),
        ("rocky", Logo.RockyLinux), ("red ?hat", Logo.RedHat), ("rhel", Logo.RedHat),
        ("alpine", Logo.Alpine), ("nixos", Logo.NixOS),
    ];

    public static Logo Of(string name) =>
        Known.FirstOrDefault(k => Regex.IsMatch(name, $@"\b{k.Word}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)).Logo;

    public static Logo Of(Distribution? distribution)
    {
        if (distribution is null) return Logo.Linux;
        var logo = Of(distribution.OperatingSystem);
        return logo is Logo.Linux ? Of(distribution.Name) : logo;
    }
}
