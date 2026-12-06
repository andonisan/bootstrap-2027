using FluentValidation;

namespace Bootstrap.BuildingBlocks.Messaging;

public sealed class MessageRetentionOptions
{
    public const string Section = "MessageRetention";

    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);

    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromHours(1);

    public int BatchSize { get; set; } = 500;
}

internal sealed class MessageRetentionOptionsValidator : AbstractValidator<MessageRetentionOptions>
{
    public MessageRetentionOptionsValidator()
    {
        RuleFor(options => options.Retention).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromDays(3650));
        RuleFor(options => options.PurgeInterval).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromDays(1));
        RuleFor(options => options.BatchSize).InclusiveBetween(1, 100_000);
    }
}
