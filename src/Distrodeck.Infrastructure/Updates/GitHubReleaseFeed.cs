using System.Runtime.InteropServices;
using System.Text.Json;
using Distrodeck.Application.Product;
using Distrodeck.Application.Updates;

namespace Distrodeck.Infrastructure.Updates;

internal sealed class GitHubReleaseFeed : IReleaseFeed
{
    private const string HashPrefix = "sha256:";

    public async Task<AppRelease?> GetLatestAsync()
    {
        try
        {
            using var client = WebClient.Create(TimeSpan.FromSeconds(20));
            return ReadRelease(await client.GetStringAsync(ProductInfo.LatestReleaseData), RuntimeInformation.OSArchitecture);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    internal static AppRelease? ReadRelease(string json, Architecture architecture)
    {
        try
        {
            using var release = JsonDocument.Parse(json);
            if (!Version.TryParse(release.RootElement.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version)) return null;
            return FindSetup(release.RootElement, architecture) is var (address, hash) ? new(version, address, hash) : new(version);
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    private static (string Address, string Hash)? FindSetup(JsonElement release, Architecture architecture)
    {
        if (!release.TryGetProperty("assets", out var assets)) return null;
        var ending = $"-{(architecture == Architecture.Arm64 ? "arm64" : "x64")}-setup.exe";
        foreach (var asset in assets.EnumerateArray().Where(a => a.GetProperty("name").GetString()!.EndsWith(ending, StringComparison.Ordinal)))
        {
            var hash = asset.TryGetProperty("digest", out var digest) ? digest.GetString() : null;
            var address = asset.GetProperty("browser_download_url").GetString()!;
            if (hash?.StartsWith(HashPrefix, StringComparison.Ordinal) == true) return (address, hash[HashPrefix.Length..]);
        }

        return null;
    }
}
