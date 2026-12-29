using Distrodeck.Domain.Distributions;
using Distrodeck.Domain.VirtualMachine;
using Distrodeck.Domain.Workspaces;

namespace Distrodeck.Tests;

public class DomainTests
{
    [Theory]
    [InlineData("[wsl2]\nmemory=10GB\nprocessors=10\n", 10L << 30, 10)]
    [InlineData("memory = 512MB", 512L << 20, null)]
    [InlineData("#memory=10GB\n#processors=2", null, null)]
    public void Limits_are_read_from_wslconfig(string text, long? memory, int? processors) =>
        Assert.Equal(new VmLimits(memory, processors), VmLimits.Parse(text));

    [Theory]
    [InlineData("eza -lah --git", "")]
    [InlineData("echo 'oi' && echo \"$HOME\" # nothing", "with 'quotes' and # hash")]
    [InlineData(@"printf 'a\n'", "backslash")]
    public void Alias_survives_a_round_trip(string command, string description)
    {
        var file = AliasFile.Parse("# my header\nexport X=1\n");
        file.Set(new("ll", command, description));
        var parsed = AliasFile.Parse(file.ToText());
        Assert.Equal(new ShellAlias("ll", command, description), Assert.Single(parsed.Aliases));
        Assert.StartsWith("# my header\nexport X=1\n", parsed.ToText());
    }

    [Fact]
    public void Renaming_keeps_the_position_and_removes_the_duplicate()
    {
        var file = AliasFile.Parse("alias a='1'\nalias b='2'\nalias c='3'\n");
        file.Set(new("c", "9"), "a");
        Assert.Equal(["c=9", "b=2"], file.Aliases.Select(a => $"{a.Name}={a.Command}"));
        file.Remove("c");
        Assert.Equal("alias b='2'\n", file.ToText());
    }

    [Theory]
    [InlineData("a b", "x", AliasError.InvalidName)]
    [InlineData("a;rm", "x", AliasError.InvalidName)]
    [InlineData("-g", "x", AliasError.InvalidName)]
    [InlineData("a\n", "x", AliasError.InvalidName)]
    [InlineData("ok", " ", AliasError.EmptyCommand)]
    [InlineData("ok", "x\ny", AliasError.MultilineCommand)]
    public void Invalid_alias_is_refused(string name, string command, AliasError error)
    {
        Assert.Equal(error, AliasFile.Validate(name, command));
        Assert.Throws<ArgumentException>(() => AliasFile.Parse("").Set(new(name, command)));
    }

    [Fact]
    public void Idle_detector_notifies_once_and_repeats_later()
    {
        var detector = new IdleDetector(TimeSpan.FromHours(2));
        var start = new DateTime(2026, 12, 28, 10, 0, 0);
        bool Observe(int minute, bool on, double cores) =>
            detector.Observe(start.AddMinutes(minute), new(on, cores, 0, start), TimeSpan.FromMinutes(30));

        Assert.False(Observe(0, true, 0.1));
        Assert.False(Observe(29, true, 0.1));
        Assert.True(Observe(30, true, 0.1));
        Assert.False(Observe(31, true, 0.1));
        Assert.True(Observe(151, true, 0.1));
        Assert.False(Observe(152, true, 2));
        Assert.False(Observe(153, true, 0.1));
        Assert.False(Observe(300, false, 0));
        Assert.Null(detector.IdleFor(start.AddMinutes(301)));
    }

    [Theory]
    [InlineData("Debian-2", null)]
    [InlineData("ubuntu", DistributionNameError.AlreadyExists)]
    [InlineData("-x", DistributionNameError.InvalidCharacters)]
    [InlineData("a b", DistributionNameError.InvalidCharacters)]
    [InlineData("a;b", DistributionNameError.InvalidCharacters)]
    public void Distribution_name_is_validated(string name, DistributionNameError? error) =>
        Assert.Equal(error, Distribution.ValidateName(name, ["Ubuntu"]));

    [Fact]
    public void Distribution_knows_its_owner()
    {
        Assert.Equal("Docker Desktop", Fakes.Distribution("docker-desktop").ManagedBy);
        Assert.True(Fakes.Distribution("Ubuntu").CanModify);
        Assert.Equal("Ubuntu 24.04", Distribution.FormatOperatingSystem("ubuntu", "24.04"));
        Assert.Equal("", Distribution.FormatOperatingSystem(null, null));
    }

    [Theory]
    [InlineData("~/projects", true)]
    [InlineData("~/my work/it's", true)]
    [InlineData("/srv/code", true)]
    [InlineData("/home/me/code", true)]
    [InlineData("~", false)]
    [InlineData("/", false)]
    [InlineData("/home", false)]
    [InlineData("/home/me", false)]
    [InlineData("~/..", false)]
    [InlineData("~/a/../..", false)]
    [InlineData("projects", false)]
    [InlineData("~/a\nb", false)]
    [InlineData("", false)]
    public void Projects_folder_is_never_the_home_folder_or_above_it(string folder, bool isValid) => Assert.Equal(isValid, ProjectsFolder.IsValid(folder, "/home/me"));

    [Fact]
    public void Projects_folder_is_only_relative_while_the_home_folder_is_unknown()
    {
        Assert.True(ProjectsFolder.IsValid("~/code", ""));
        Assert.False(ProjectsFolder.IsValid("/home/me", ""));
        Assert.Equal("/home/me/code/a", new Distrodeck.Application.Workspaces.WorkspaceSnapshot { Home = "/home/me", ProjectsFolder = "~/code" }.GetProjectDirectory(new("a", "")));
    }
}
