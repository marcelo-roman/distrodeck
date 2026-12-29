using Distrodeck.Domain.Distributions;
using Distrodeck.Presentation.Common;
using Distrodeck.Presentation.Distributions;

namespace Distrodeck.Tests;

public sealed class DistributionLogoTests
{
    [Theory]
    [InlineData("Ubuntu 24.04 LTS", Logo.Ubuntu)]
    [InlineData("Debian GNU/Linux", Logo.Debian)]
    [InlineData("Fedora Linux 45", Logo.Fedora)]
    [InlineData("Arch Linux", Logo.Arch)]
    [InlineData("Archlinux", Logo.Arch)]
    [InlineData("Kali Linux Rolling", Logo.Kali)]
    [InlineData("openSUSE Tumbleweed", Logo.OpenSuse)]
    [InlineData("SUSE Linux Enterprise 16.1", Logo.Suse)]
    [InlineData("AlmaLinux OS Kitten 10", Logo.AlmaLinux)]
    [InlineData("Rocky Linux Plus 9 (CIQ)", Logo.RockyLinux)]
    [InlineData("Red Hat Enterprise Linux 10", Logo.RedHat)]
    [InlineData("Azure Linux 4", Logo.Linux)]
    [InlineData("Oracle Linux 9.5", Logo.Linux)]
    [InlineData("research", Logo.Linux)]
    [InlineData("", Logo.Linux)]
    public void Logo_comes_from_the_name_of_the_system(string name, Logo expected) => Assert.Equal(expected, DistributionLogos.Of(name));

    [Theory]
    [InlineData("ubuntu-tests", "Debian 13", Logo.Debian)]
    [InlineData("Ubuntu-clone", "", Logo.Ubuntu)]
    [InlineData("dev", "", Logo.Linux)]
    public void System_is_worth_more_than_the_name_the_user_chose(string name, string system, Logo expected) =>
        Assert.Equal(expected, DistributionLogos.Of(new Distribution(name, 2, false, false, system, "", 0)));
}
