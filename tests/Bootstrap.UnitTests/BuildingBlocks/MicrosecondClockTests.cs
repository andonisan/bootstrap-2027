using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.Extensions.Time.Testing;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class MicrosecondClockTests
{
    [Fact]
    public void The_time_is_cut_to_the_microsecond_postgresql_keeps()
    {
        var fake = new FakeTimeProvider(new DateTimeOffset(2026, 12, 6, 20, 49, 22, TimeSpan.Zero).AddTicks(8_332_652));
        var clock = new MicrosecondClock(fake);

        Assert.Equal(new DateTimeOffset(2026, 12, 6, 20, 49, 22, TimeSpan.Zero).AddTicks(8_332_650), clock.GetUtcNow());
    }

    [Fact]
    public void Timestamps_timers_and_the_zone_are_the_inner_clocks()
    {
        var fake = new FakeTimeProvider();
        var clock = new MicrosecondClock(fake);
        var fired = 0;
        using var timer = clock.CreateTimer(_ => fired++, null, TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan);

        fake.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(1, fired);
        Assert.Equal(fake.GetTimestamp(), clock.GetTimestamp());
        Assert.Equal(fake.TimestampFrequency, clock.TimestampFrequency);
        Assert.Equal(fake.LocalTimeZone, clock.LocalTimeZone);
        Assert.Equal(0, MicrosecondClock.OfTheSystem.GetUtcNow().Ticks % TimeSpan.TicksPerMicrosecond);
    }
}
