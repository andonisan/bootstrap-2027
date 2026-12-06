namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// A fact one module tells the others. It lives in the module's Contracts project, and only that module
/// creates it (BOOT003). Its <see cref="Id"/> is the message id the consumers' inboxes deduplicate on.
/// </summary>
public interface IIntegrationEvent
{
    Guid Id { get; }

    DateTimeOffset OccurredAt { get; }

    /// <summary>The thing whose events go out in the order they occurred (an item's id), or null; implemented explicitly, out of the payload.</summary>
    string? OrderingKey => null;
}
