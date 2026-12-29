using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using Distrodeck.Application.Product;
using Distrodeck.Application.Statistics;
using Distrodeck.Application.Updates;

namespace Distrodeck.Infrastructure.Statistics;

// Aptabase: open source, made for apps, and it keeps neither the IP address nor anything that identifies a person.
internal sealed class AptabaseSender(string key, HttpMessageHandler? handler = null) : IStatisticsSender
{
    private static readonly Dictionary<string, string> Hosts = new() { ["EU"] = "https://eu.aptabase.com", ["US"] = "https://us.aptabase.com" };

    private readonly string? _host = key.Split('-') is ["A", var region, _] ? Hosts.GetValueOrDefault(region) : null;

    public bool IsAvailable => _host is not null;

    public async Task<bool> SendAsync(IReadOnlyList<StatisticsEvent> events)
    {
        try
        {
            using var client = handler is null ? Updates.WebClient.Create(TimeSpan.FromSeconds(10)) : new HttpClient(handler, disposeHandler: false);
            using var request = new HttpRequestMessage(HttpMethod.Post, $"{_host}/api/v0/events") { Content = JsonContent.Create(events.Select(Describe)) };
            request.Headers.Add("App-Key", key);
            using var response = await client.SendAsync(request);
            return !IsWorthRepeating(response.StatusCode);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private static bool IsWorthRepeating(HttpStatusCode status) => status is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests or >= HttpStatusCode.InternalServerError;

    private static object Describe(StatisticsEvent e) => new
    {
        timestamp = e.At.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
        sessionId = e.Session,
        eventName = e.Name,
        systemProps = new
        {
            isDebug = false,
            osName = "Windows",
            osVersion = Environment.OSVersion.Version.ToString(3),
            locale = CultureInfo.CurrentUICulture.Name,
            appVersion = $"{UpdateChecker.CurrentVersion}",
            sdkVersion = $"{nameof(Distrodeck)}@{UpdateChecker.CurrentVersion}",
        },
        props = e.Details,
    };
}
