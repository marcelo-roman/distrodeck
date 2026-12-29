using System.Net;
using System.Text.Json;
using Distrodeck.Application.Audit;
using Distrodeck.Application.Statistics;
using Distrodeck.Application.VirtualMachine;
using Distrodeck.Domain.Audit;
using Distrodeck.Infrastructure.Statistics;

namespace Distrodeck.Tests;

public sealed class StatisticsTests
{
    private readonly FakeSettingsStore _settings = new();
    private readonly FakeClock _clock = new();
    private readonly FakeProbe _probe = new();
    private readonly FakeSender _sender = new();
    private readonly AuditTrail _audit;
    private readonly WslConnection _connection;
    private readonly StatisticsRecorder _recorder;

    public StatisticsTests()
    {
        _audit = new(new FakeAuditStore(), _settings, _clock);
        _connection = new(_probe, _clock);
        _recorder = new(_sender, _settings, _audit, _connection, _clock);
    }

    private IEnumerable<string> Sent => _sender.Sent.Select(e => string.Join(' ', e.Details.Values.Prepend(e.Name)));

    [Theory]
    [InlineData(null)]
    [InlineData(false)]
    public async Task Nothing_is_kept_or_sent_without_a_yes(bool? answer)
    {
        _settings.Current.SharesStatistics = answer;
        await UseEverythingAsync();
        await SampleAsync();
        Assert.Empty(_sender.Sent);

        _recorder.Answer(true);
        await SampleAsync();
        Assert.Equal(["app_opened"], Sent);
    }

    [Fact]
    public async Task A_build_without_a_key_does_not_even_ask()
    {
        _sender.IsAvailable = false;
        _settings.Current.SharesStatistics = true;
        await UseEverythingAsync();
        await SampleAsync();
        Assert.False(_recorder.NeedsAnswer);
        Assert.Empty(_sender.Sent);
        Assert.False(new AptabaseSender("").IsAvailable);
        Assert.False(new AptabaseSender("A-XX-123").IsAvailable);
    }

    [Fact]
    public async Task Only_what_the_app_calls_things_is_sent_and_all_of_it_is_documented()
    {
        _recorder.Answer(true);
        await UseEverythingAsync();
        await SampleAsync();
        Assert.Equal(
            ["app_opened", "page_opened Activity", "action ContainerStopped Succeeded", "action CommandRun Failed", "wsl_not_responding", "error InvalidOperationException"], Sent);
        Assert.DoesNotContain("secret", JsonSerializer.Serialize(_sender.Sent));

        foreach (var document in new[] { "privacy.md", "privacy.pt-BR.md" })
        {
            var text = File.ReadAllText(Path.Combine(ArchitectureTests.FindRepository(), "docs", document));
            Assert.All(_sender.Sent, e => Assert.All(e.Details.Keys.Prepend(e.Name), name => Assert.Contains($"`{name}`", text)));
        }
    }

    [Fact]
    public async Task Events_wait_for_the_network_and_disappear_with_a_no()
    {
        _recorder.Answer(true);
        _sender.IsReachable = false;
        await SampleAsync();
        _recorder.CountPage("Home");
        _sender.IsReachable = true;
        await _recorder.OnSampledAsync();
        Assert.Empty(_sender.Sent);
        await SampleAsync();
        Assert.Equal(["app_opened", "page_opened Home"], Sent);

        _recorder.CountPage("Ports");
        _recorder.Answer(false);
        _recorder.Answer(true);
        await SampleAsync();
        Assert.Equal(2, _sender.Sent.Count);
    }

    [Fact]
    public async Task Events_go_in_small_groups_and_a_long_pause_starts_another_session()
    {
        _recorder.Answer(true);
        for (var i = 0; i < 300; i++) _recorder.CountPage("Home");
        await SampleAsync();
        Assert.Equal(StatisticsRecorder.LargestBatch, _sender.Sent.Count);
        for (var i = 0; i < 20; i++) await SampleAsync();
        Assert.Equal(200, _sender.Sent.Count);

        _clock.Now += TimeSpan.FromHours(2);
        _recorder.CountPage("Home");
        await SampleAsync();
        Assert.Equal(2, _sender.Sent.Select(e => e.Session).Distinct().Count());
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, true)]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.TooManyRequests, false)]
    [InlineData(HttpStatusCode.BadGateway, false)]
    public async Task Service_receives_the_events_in_its_format(HttpStatusCode status, bool isDone)
    {
        var service = new FakeService(status);
        var sender = new AptabaseSender("A-EU-1234567890", service);
        Assert.True(sender.IsAvailable);
        Assert.Equal(isDone, await sender.SendAsync([new(_clock.Now, "s1", "page_opened", new Dictionary<string, string> { ["page"] = "Home" })]));
        Assert.Equal("POST https://eu.aptabase.com/api/v0/events A-EU-1234567890", service.Request);

        var sent = JsonDocument.Parse(service.Body).RootElement[0];
        Assert.Equal(("2026-12-28T12:00:00.000Z", "s1", "page_opened"), (sent.GetProperty("timestamp").GetString(), sent.GetProperty("sessionId").GetString(), sent.GetProperty("eventName").GetString()));
        Assert.Equal(["isDebug", "osName", "osVersion", "locale", "appVersion", "sdkVersion"], sent.GetProperty("systemProps").EnumerateObject().Select(p => p.Name));
        Assert.Equal("Home", sent.GetProperty("props").GetProperty("page").GetString());
    }

    private async Task UseEverythingAsync()
    {
        _recorder.CountPage("Activity");
        await _audit.TrackAsync(AuditAction.ContainerStopped, "secret-container", () => Task.CompletedTask, "secret-distribution");
        await Assert.ThrowsAsync<InvalidOperationException>(() => _audit.TrackAsync(AuditAction.CommandRun, "secret", () => throw new InvalidOperationException("/home/secret")));
        using (_audit.AsAutomatic()) _audit.Track(AuditAction.BackupMade, "secret", () => { });
        _audit.Observe(AuditAction.WslStopped);
        _probe.Answers = false;
        await _connection.CheckAsync();
        _probe.Answers = true;
        await _connection.CheckAsync();
        _recorder.CountError(new InvalidOperationException("/home/secret"));
    }

    private Task SampleAsync()
    {
        _clock.Now += TimeSpan.FromMinutes(1);
        return _recorder.OnSampledAsync();
    }

    private sealed class FakeSender : IStatisticsSender
    {
        public bool IsAvailable { get; set; } = true;
        public bool IsReachable { get; set; } = true;
        public List<StatisticsEvent> Sent { get; } = [];

        public Task<bool> SendAsync(IReadOnlyList<StatisticsEvent> events)
        {
            if (IsReachable) Sent.AddRange(events);
            return Task.FromResult(IsReachable);
        }
    }

    private sealed class FakeService(HttpStatusCode status) : HttpMessageHandler
    {
        public string Request { get; private set; } = "";
        public string Body { get; private set; } = "";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = $"{request.Method} {request.RequestUri} {request.Headers.GetValues("App-Key").Single()}";
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new(status);
        }
    }
}
