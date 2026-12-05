namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>A message a consumer has handled. Its key, the message id and the handler, makes a redelivery a no-op.</summary>
public sealed class InboxMessage(Guid messageId, string handler, DateTimeOffset processedAt)
{
    public const int HandlerMaxLength = 200;

    public Guid MessageId { get; private set; } = messageId;

    public string Handler { get; private set; } = handler;

    public DateTimeOffset ProcessedAt { get; private set; } = processedAt;
}
