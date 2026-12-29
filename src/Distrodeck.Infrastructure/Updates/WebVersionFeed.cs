using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Distrodeck.Application.Tools;
using Distrodeck.Domain.Tools;

namespace Distrodeck.Infrastructure.Updates;

internal sealed partial class WebVersionFeed : IVersionFeed
{
    private const int StartOfText = 4096;
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(15);

    private readonly HttpClient _client = WebClient.Create(Timeout);
    private readonly HttpClient _redirects = WebClient.Create(Timeout, followsRedirects: false);

    public async Task<string?> GetLatestAsync(VersionSource source)
    {
        try
        {
            return source.Kind switch
            {
                VersionSourceKind.GitHub => await ReadGitHubAsync(source.Address),
                VersionSourceKind.NodeLongSupport => FindNodeLongSupport(await _client.GetStringAsync(source.Address)),
                _ => FindVersion(await ReadStartAsync(source.Address)),
            };
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or IOException)
        {
            return null;
        }
    }

    // The page of the latest version sends to the address of that version. The API would answer only 60 times an hour.
    private async Task<string?> ReadGitHubAsync(string repository)
    {
        using var response = await _redirects.GetAsync($"https://github.com/{repository}/releases/latest", HttpCompletionOption.ResponseHeadersRead);
        return response.Headers.Location is { } address ? FindVersion(Uri.UnescapeDataString(address.Segments[^1])) : null;
    }

    private async Task<string> ReadStartAsync(string address)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.Range = new RangeHeaderValue(0, StartOfText - 1);
        using var response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
        response.EnsureSuccessStatusCode();
        await using var content = await response.Content.ReadAsStreamAsync();
        var buffer = new byte[StartOfText];
        return Encoding.UTF8.GetString(buffer, 0, await content.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false));
    }

    internal static string? FindVersion(string text) => VersionNumber().Match(text) is { Success: true } match ? match.Value : null;

    internal static string? FindNodeLongSupport(string json)
    {
        try
        {
            using var versions = JsonDocument.Parse(json);
            var latest = versions.RootElement.EnumerateArray().FirstOrDefault(v => v.GetProperty("lts").ValueKind == JsonValueKind.String);
            return latest.ValueKind == JsonValueKind.Object ? latest.GetProperty("version").GetString()?.TrimStart('v') : null;
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"\d+\.\d+(\.\d+)?")]
    private static partial Regex VersionNumber();
}
