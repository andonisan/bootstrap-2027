namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>How the outbox dispatcher polls and retries; bound from the <c>Outbox</c> configuration section.</summary>
public sealed class OutboxOptions
{
    public const string Section = "Outbox";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);

    public int BatchSize { get; set; } = 20;

    public int MaxAttempts { get; set; } = 8;

    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);

    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>The wait after the given number of failed attempts: the base delay, doubled each time, up to the maximum.</summary>
    public TimeSpan DelayAfter(int failedAttempts)
    {
        var doublings = Math.Min(Math.Max(failedAttempts - 1, 0), 30);
        var delay = RetryBaseDelay * Math.Pow(2, doublings);
        return TimeSpan.FromTicks(Math.Min(delay.Ticks, RetryMaxDelay.Ticks));
    }
}
