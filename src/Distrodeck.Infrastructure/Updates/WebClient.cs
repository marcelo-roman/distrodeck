using System.Net.Http.Headers;

namespace Distrodeck.Infrastructure.Updates;

internal static class WebClient
{
    public static HttpClient Create(TimeSpan timeout, bool followsRedirects = true)
    {
        var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = followsRedirects }) { Timeout = timeout };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Distrodeck", null));
        return client;
    }
}
