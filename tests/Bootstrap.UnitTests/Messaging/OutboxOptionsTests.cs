using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.UnitTests.Messaging;

public sealed class OutboxOptionsTests
{
    private static readonly OutboxOptions Options = new() { RetryBaseDelay = TimeSpan.FromSeconds(2), RetryMaxDelay = TimeSpan.FromSeconds(30) };

    [Theory]
    [InlineData(0, 2)]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(4, 16)]
    [InlineData(5, 30)]
    [InlineData(1000, 30)]
    public void The_wait_doubles_after_each_failure_up_to_the_maximum(int failedAttempts, int seconds)
    {
        Assert.Equal(TimeSpan.FromSeconds(seconds), Options.DelayAfter(failedAttempts));
    }

    [Fact]
    public void The_defaults_poll_every_second_and_give_up_after_eight_attempts()
    {
        var defaults = new OutboxOptions();

        Assert.Equal(TimeSpan.FromSeconds(1), defaults.PollInterval);
        Assert.Equal(20, defaults.BatchSize);
        Assert.Equal(8, defaults.MaxAttempts);
        Assert.Equal(TimeSpan.FromSeconds(2), defaults.RetryBaseDelay);
        Assert.Equal(TimeSpan.FromMinutes(5), defaults.RetryMaxDelay);
        Assert.Equal("Outbox", OutboxOptions.Section);
    }
}
