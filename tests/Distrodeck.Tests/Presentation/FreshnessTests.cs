using Distrodeck.Presentation.Common;

namespace Distrodeck.Tests;

public class FreshnessTests
{
    private static readonly TimeSpan Age = TimeSpan.FromMinutes(5);

    [Fact]
    public void A_reading_is_old_before_it_happens_after_its_age_and_when_it_expires()
    {
        var clock = new FakeClock();
        var freshness = new Freshness(clock);
        Assert.True(freshness.IsOlderThan(Age));

        freshness.Mark();
        clock.Now += Age - TimeSpan.FromSeconds(1);
        Assert.False(freshness.IsOlderThan(Age));
        clock.Now += TimeSpan.FromSeconds(1);
        Assert.True(freshness.IsOlderThan(Age));

        freshness.Mark();
        freshness.Expire();
        Assert.True(freshness.IsOlderThan(Age));
    }
}
