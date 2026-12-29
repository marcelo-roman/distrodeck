using Distrodeck.Application.Errors;
using Distrodeck.Application.VirtualMachine;

namespace Distrodeck.Tests;

public sealed class ConnectionTests
{
    private readonly FakeProbe _probe = new();
    private readonly FakeClock _clock = new();
    private readonly WslConnection _connection;
    private int _changes;

    public ConnectionTests()
    {
        _connection = new(_probe, _clock);
        _connection.Changed += (_, _) => _changes++;
    }

    [Fact]
    public async Task A_slow_command_alone_does_not_mean_that_wsl_is_silent()
    {
        await _connection.CheckAsync("Ubuntu", _clock.Now);
        Assert.True(_connection.IsResponding);
        Assert.Equal(0, _changes);
        await _connection.EnsureRespondingAsync();
    }

    [Fact]
    public async Task Silence_counts_from_the_command_without_an_answer()
    {
        var askedAt = _clock.Now;
        await GoSilentAsync(askedAt);
        Assert.Equal(askedAt, _connection.SilentSince);
        var error = await Assert.ThrowsAsync<WslNotRespondingException>(_connection.EnsureRespondingAsync);
        Assert.Equal(askedAt, error.Since);
    }

    [Fact]
    public async Task Checks_are_repeated_at_growing_intervals_until_wsl_answers()
    {
        await GoSilentAsync(_clock.Now);
        List<int> asked = [];
        for (var second = 5; second <= 200; second += 5)
        {
            _clock.Now += VmWatcher.Interval;
            var before = _probe.Asked;
            await _connection.OnSampledAsync();
            if (_probe.Asked > before) asked.Add(second);
        }

        Assert.Equal([10, 30, 70, 130, 190], asked);

        _probe.Answers = true;
        _clock.Now += TimeSpan.FromMinutes(1);
        await _connection.OnSampledAsync();
        Assert.True(_connection.IsResponding);
        Assert.Equal(2, _changes);
    }

    [Fact]
    public async Task Nothing_is_asked_while_wsl_answers()
    {
        _clock.Now += TimeSpan.FromHours(1);
        await _connection.OnSampledAsync();
        Assert.Equal(0, _probe.Asked);
    }

    [Fact]
    public async Task A_long_operation_of_the_app_is_not_a_failure()
    {
        using (_connection.Occupy()) await GoSilentAsync(_clock.Now);
        Assert.True(_connection.IsResponding);

        await GoSilentAsync(_clock.Now);
        Assert.False(_connection.IsResponding);
    }

    private Task GoSilentAsync(DateTimeOffset askedAt)
    {
        _probe.Answers = false;
        return _connection.CheckAsync("Ubuntu", askedAt);
    }
}
