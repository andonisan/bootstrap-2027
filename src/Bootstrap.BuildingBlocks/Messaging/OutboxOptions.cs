using System.ComponentModel.DataAnnotations;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// How the outbox dispatcher polls and retries; bound from the <c>Outbox</c> configuration section and checked when the
/// app starts, so a wrong value stops it instead of a dispatcher that never polls.
/// </summary>
public sealed class OutboxOptions
{
    public const string Section = "Outbox";

    [Range(typeof(TimeSpan), "00:00:00.001", "1.00:00:00")]
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);

    [Range(1, 1000)]
    public int BatchSize { get; set; } = 20;

    [Range(1, 100)]
    public int MaxAttempts { get; set; } = 8;

    [Range(typeof(TimeSpan), "00:00:00", "1.00:00:00")]
    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);

    [Range(typeof(TimeSpan), "00:00:00", "1.00:00:00")]
    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);

    /// <summary>The wait after the given number of failed attempts: the base delay, doubled each time, up to the maximum.</summary>
    public TimeSpan DelayAfter(int failedAttempts)
    {
        var doublings = Math.Min(Math.Max(failedAttempts - 1, 0), 30);
        var delay = RetryBaseDelay * Math.Pow(2, doublings);
        return TimeSpan.FromTicks(Math.Min(delay.Ticks, RetryMaxDelay.Ticks));
    }
}
