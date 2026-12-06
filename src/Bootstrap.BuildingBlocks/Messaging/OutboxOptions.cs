using FluentValidation;

namespace Bootstrap.BuildingBlocks.Messaging;

public sealed class OutboxOptions
{
    public const string Section = "Outbox";

    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(1);

    public int BatchSize { get; set; } = 20;

    public int MaxAttempts { get; set; } = 8;

    public TimeSpan RetryBaseDelay { get; set; } = TimeSpan.FromSeconds(2);

    public TimeSpan RetryMaxDelay { get; set; } = TimeSpan.FromMinutes(5);

    public TimeSpan DelayAfter(int failedAttempts)
    {
        var doublings = Math.Min(Math.Max(failedAttempts - 1, 0), 30);
        var delay = RetryBaseDelay * Math.Pow(2, doublings);
        return TimeSpan.FromTicks(Math.Min(delay.Ticks, RetryMaxDelay.Ticks));
    }
}

internal sealed class OutboxOptionsValidator : AbstractValidator<OutboxOptions>
{
    public OutboxOptionsValidator()
    {
        RuleFor(options => options.PollInterval).InclusiveBetween(TimeSpan.FromMilliseconds(1), TimeSpan.FromDays(1));
        RuleFor(options => options.BatchSize).InclusiveBetween(1, 1000);
        RuleFor(options => options.MaxAttempts).InclusiveBetween(1, 100);
        RuleFor(options => options.RetryBaseDelay).InclusiveBetween(TimeSpan.Zero, TimeSpan.FromDays(1));
        RuleFor(options => options.RetryMaxDelay).InclusiveBetween(TimeSpan.Zero, TimeSpan.FromDays(1));
    }
}
