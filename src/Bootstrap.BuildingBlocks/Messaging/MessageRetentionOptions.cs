using System.ComponentModel.DataAnnotations;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>How long processed outbox and inbox rows are kept; bound from the <c>MessageRetention</c> configuration section.</summary>
public sealed class MessageRetentionOptions
{
    public const string Section = "MessageRetention";

    /// <summary>
    /// A processed row older than this is deleted. An inbox row is needed only until the outbox's last retry (about 8 minutes
    /// with the defaults); after that, nothing delivers its message again. Given-up outbox rows stay for a person to look at.
    /// </summary>
    [Range(typeof(TimeSpan), "00:00:01", "3650.00:00:00")]
    public TimeSpan Retention { get; set; } = TimeSpan.FromDays(7);

    [Range(typeof(TimeSpan), "00:00:01", "1.00:00:00")]
    public TimeSpan PurgeInterval { get; set; } = TimeSpan.FromHours(1);

    [Range(1, 100_000)]
    public int BatchSize { get; set; } = 500;
}
