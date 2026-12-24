using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Notifications.Domain;

internal sealed class Notification : AggregateRoot
{
    private Notification(NotificationId id, MessageId messageId, Recipient recipient, Subject subject, Body body, SentAt sentAt)
    {
        Id = id;
        MessageId = messageId;
        Recipient = recipient;
        Subject = subject;
        Body = body;
        SentAt = sentAt;
    }

    public NotificationId Id { get; private set; }

    public MessageId MessageId { get; private set; }

    public Recipient Recipient { get; private set; }

    public Subject Subject { get; private set; }

    public Body Body { get; private set; }

    public SentAt SentAt { get; private set; }

    public static Notification ItemAssigned(MessageId messageId, Recipient recipient, ItemMention item, SentAt sentAt) =>
        new(NotificationId.New(sentAt), messageId, recipient, Subject.From($"Assigned to you: {item.Title}"), Body.AssignedFor(item), sentAt);

    public static Notification ItemDueSoon(MessageId messageId, Recipient recipient, DueMention item, SentAt sentAt) =>
        new(NotificationId.New(sentAt), messageId, recipient, Subject.From($"Due soon: {item.Title}"), Body.DueSoonFor(item), sentAt);

    public static Notification ItemOverdue(MessageId messageId, Recipient recipient, DueMention item, SentAt sentAt) =>
        new(NotificationId.New(sentAt), messageId, recipient, Subject.From($"Overdue: {item.Title}"), Body.OverdueFor(item), sentAt);

    public static Notification ItemNudged(MessageId messageId, Recipient recipient, DueMention item, SentAt sentAt) =>
        new(NotificationId.New(sentAt), messageId, recipient, Subject.From($"A nudge: {item.Title}"), Body.NudgedFor(item), sentAt);

    public static Notification ItemCompleted(MessageId messageId, Recipient recipient, ItemMention item, SentAt sentAt) =>
        new(NotificationId.New(sentAt), messageId, recipient, Subject.From($"Done: {item.Title}"), Body.CompletedFor(item), sentAt);
}
