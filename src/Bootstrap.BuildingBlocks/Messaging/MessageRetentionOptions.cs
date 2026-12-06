using FluentValidation;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>How long processed outbox and inbox rows are kept; bound from the <c>MessageRetention</c> configuration section.</summary>
public sealed class MessageRetentionOptions
{
    public const string Section = "MessageRetention";

    /// <summary>
    /// A processed row older than this is deleted. An inbox row is needed only until the outbox's last retry (about 8 minutes
    /// with the defaults); after that, nothing delivers its message again. Given-up outbox rows stay for a person to look at.
    /// </summary>
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);

    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromHours(1);

    public int BatchSize { get; set; } = 500;
}

/// <summary>The ranges of <see cref="MessageRetentionOptions"/>, checked when the app starts.</summary>
internal sealed class MessageRetentionOptionsValidator : AbstractValidator<MessageRetentionOptions>
{
    public MessageRetentionOptionsValidator()
    {
        RuleFor(options => options.Retention).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromDays(3650));
        RuleFor(options => options.PurgeInterval).InclusiveBetween(TimeSpan.FromSeconds(1), TimeSpan.FromDays(1));
        RuleFor(options => options.BatchSize).InclusiveBetween(1, 100_000);
    }
}
