using Distrodeck.Application.Tools;
using Distrodeck.Domain.Commands;
using Distrodeck.Domain.Tools;

namespace Distrodeck.Tests;

public sealed class ToolServiceTests
{
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeFeed _feed = new();
    private readonly FakeClock _clock = new();
    private readonly ToolService _service;

    public ToolServiceTests() => _service = new(new FakeToolGateway(), _feed, _settings, _clock);

    [Theory]
    [InlineData("1.36.0", "v1.38.0", true, false)]
    [InlineData("24.2.0", "26.3.0", true, true)]
    [InlineData("1.38.0", "1.38.0", false, false)]
    [InlineData("1.38", "1.38.0", false, false)]
    [InlineData("1.9.0", "1.10.0", true, false)]
    [InlineData("?", "1.10.0", false, false)]
    [InlineData("99999999999.1", "1.0", false, false)]
    public void Versions_are_compared_by_number(string current, string latest, bool isNewer, bool isMajorJump)
    {
        Assert.Equal(isNewer, ToolVersion.IsNewer(latest, current));
        Assert.Equal(isMajorJump, ToolVersion.IsMajorJump(latest, current));
    }

    [Theory]
    [InlineData("kubectl", InstalledTool.UserOrigin, true, true)]
    [InlineData("kubectl", InstalledTool.SharedOrigin, true, true)]
    [InlineData("kubectl", InstalledTool.SystemOrigin, false, true)]
    [InlineData("node", InstalledTool.SharedOrigin, false, true)]
    [InlineData("node", "nvm", false, false)]
    [InlineData("git", InstalledTool.SystemOrigin, false, true)]
    public void Only_what_the_app_can_replace_is_updated_or_removed(string id, string origin, bool canUpdate, bool canRemove)
    {
        var status = Read(new InstalledTool(id, "1.0.0", origin, "") { Path = $"/opt/{id}" });
        Assert.Equal((canUpdate, canRemove, false), (status.CanUpdate, status.CanRemove, status.CanInstall));
    }

    [Fact]
    public void Installing_prepares_as_administrator_and_installs_as_the_user()
    {
        var steps = _service.BuildInstall("Ubuntu", Find("kubectl"));
        Assert.Equal([("prepare kubectl", CommandTarget.Root), ("install kubectl ", CommandTarget.Linux)], steps.Select(s => (s.Text, s.Target)));
        Assert.Equal([("prepare docker", CommandTarget.Root)], _service.BuildInstall("Ubuntu", Find("docker")).Select(s => (s.Text, s.Target)));
    }

    [Theory]
    [InlineData(InstalledTool.UserOrigin, "/home/ana/.local/bin", CommandTarget.Linux)]
    [InlineData(InstalledTool.SharedOrigin, "/usr/local/bin", CommandTarget.Root)]
    public void Update_replaces_the_program_where_it_is(string origin, string folder, CommandTarget target)
    {
        var step = _service.BuildUpdate("Ubuntu", Read(new InstalledTool("helm", "1.0.0", origin, "") { Path = $"{folder}/helm" }))[^1];
        Assert.Equal(($"install helm {folder}", target), (step.Text, step.Target));
    }

    [Fact]
    public void Update_uses_the_command_of_who_installed_it()
    {
        var tool = Read(new InstalledTool("typescript", "5.0.0", "npm", "npm i -g typescript@latest"));
        Assert.Equal("npm i -g typescript@latest", Assert.Single(_service.BuildUpdate("Ubuntu", tool)).Text);
        Assert.Throws<ArgumentException>(() => _service.BuildRemove(tool));
    }

    [Fact]
    public async Task Versions_are_asked_again_only_when_old_or_forced_and_survive_a_failure()
    {
        await _service.RefreshVersionsAsync();
        var asked = _feed.Asked;
        await _service.RefreshVersionsAsync();
        Assert.Equal(asked, _feed.Asked);
        Assert.Equal("9.9.9", Find("kubectl").LatestVersion);

        (_feed.Version, _clock.Now) = (null, _clock.Now.AddHours(7));
        await _service.RefreshVersionsAsync();
        Assert.Equal(asked * 2, _feed.Asked);
        Assert.Equal("9.9.9", Find("kubectl").LatestVersion);
    }

    private ToolStatus Find(string id) => _service.GetTools("Ubuntu").Single(t => t.Id == id);

    private ToolStatus Read(InstalledTool tool)
    {
        _settings.Current.GetWorkspace("Ubuntu").Tools = [tool];
        return Find(tool.Name);
    }

    private sealed class FakeFeed : IVersionFeed
    {
        public string? Version { get; set; } = "9.9.9";
        public int Asked { get; private set; }

        public Task<string?> GetLatestAsync(VersionSource source)
        {
            Asked++;
            return Task.FromResult(Version);
        }
    }
}
