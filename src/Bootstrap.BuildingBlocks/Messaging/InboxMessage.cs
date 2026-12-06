namespace Bootstrap.BuildingBlocks.Messaging;

public sealed class InboxMessage(Guid messageId, string handler, DateTimeOffset processedAt)
{
    public const int HandlerMaxLength = 200;

    public Guid MessageId { get; private set; } = messageId;

    public string Handler { get; private set; } = handler;

    public DateTimeOffset ProcessedAt { get; private set; } = processedAt;
}
