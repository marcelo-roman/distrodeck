using System.Runtime.InteropServices;
using System.Security.Cryptography;
using Distrodeck.Domain.Audit;
using Distrodeck.Infrastructure.Desktop;
using Distrodeck.Infrastructure.Settings;
using Distrodeck.Infrastructure.Updates;

namespace Distrodeck.Tests;

public sealed class UpdateTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("distrodeck-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Theory]
    [InlineData(Architecture.X64, "https://x/x64")]
    [InlineData(Architecture.Arm64, null)]
    public void Installer_is_only_offered_with_a_hash_to_check(Architecture architecture, string? expected)
    {
        const string json = """
            { "tag_name": "v2.0.0", "assets": [
              { "name": "Distrodeck-2.0.0-x64-portable.zip", "browser_download_url": "https://x/zip", "digest": "sha256:00" },
              { "name": "Distrodeck-2.0.0-x64-setup.exe", "browser_download_url": "https://x/x64", "digest": "sha256:ab" },
              { "name": "Distrodeck-2.0.0-arm64-setup.exe", "browser_download_url": "https://x/arm64", "digest": null } ] }
            """;
        var release = GitHubReleaseFeed.ReadRelease(json, architecture)!;
        Assert.Equal((new Version(2, 0, 0), expected), (release.Version, release.SetupAddress));
    }

    [Fact]
    public async Task Downloaded_file_that_is_not_the_published_one_is_deleted()
    {
        var path = Path.Combine(_folder, "setup.exe");
        await File.WriteAllTextAsync(path, "good");
        await SetupInstaller.CheckAsync(path, Convert.ToHexString(SHA256.HashData("good"u8)).ToLowerInvariant());
        await Assert.ThrowsAsync<InvalidDataException>(() => SetupInstaller.CheckAsync(path, new string('0', 64)));
        Assert.False(File.Exists(path));
    }

    [Theory]
    [InlineData("""[{ "version": "v27.0.0", "lts": false }, { "version": "v26.3.0", "lts": "X" }, { "version": "v24.1.0", "lts": "Y" }]""", "26.3.0")]
    [InlineData("[]", null)]
    [InlineData("<html>", null)]
    public void Node_with_long_support_is_chosen(string json, string? expected) => Assert.Equal(expected, WebVersionFeed.FindNodeLongSupport(json));

    [Theory]
    [InlineData("go1.27.5\ntime 2026-12-01", "1.27.5")]
    [InlineData("v1.38.0", "1.38.0")]
    [InlineData("bun-v1.4.2", "1.4.2")]
    [InlineData("nothing", null)]
    public void Version_is_found_in_the_text(string text, string? expected) => Assert.Equal(expected, WebVersionFeed.FindVersion(text));

    [Fact]
    public void History_survives_a_damaged_line()
    {
        var store = new JsonAuditStore(_folder);
        store.Append(new(DateTimeOffset.UnixEpoch, AuditAction.WslStarted));
        File.AppendAllText(Path.Combine(_folder, "audit.jsonl"), "{ \"At\": \n");
        store.Append(new(DateTimeOffset.UnixEpoch, AuditAction.CommandRun, "top", AuditOutcome.Failed, Detail: "a\nb"));
        Assert.Equal([AuditAction.WslStarted, AuditAction.CommandRun], store.Load().Select(e => e.Action));
        Assert.Equal("a\nb", store.Load()[1].Detail);

        store.Replace([]);
        Assert.Empty(store.Load());
    }

    [Theory]
    [InlineData("simple", "simple")]
    [InlineData("", "\"\"")]
    [InlineData("a b", "\"a b\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData("C:\\my folder\\", "\"C:\\my folder\\\\\"")]
    [InlineData("C:\\x\\", "C:\\x\\")]
    public void Arguments_are_quoted_for_windows(string argument, string expected) => Assert.Equal(expected, CommandLine.Join([argument]));
}
