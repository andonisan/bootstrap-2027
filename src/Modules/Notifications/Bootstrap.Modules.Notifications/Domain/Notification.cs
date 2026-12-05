using System.Globalization;

namespace Bootstrap.Modules.Notifications.Domain;

/// <summary>A mail sent to a person because of an event: what was sent, to whom, and for which message.</summary>
internal sealed class Notification
{
    public const int RecipientMaxLength = 254;
    public const int SubjectMaxLength = 300;

    private Notification(Guid id, Guid messageId, string recipient, string subject, string body, DateTimeOffset sentAt)
    {
        Id = id;
        MessageId = messageId;
        Recipient = recipient;
        Subject = subject;
        Body = body;
        SentAt = sentAt;
    }

    public Guid Id { get; private set; }

    public Guid MessageId { get; private set; }

    public string Recipient { get; private set; }

    public string Subject { get; private set; }

    public string Body { get; private set; }

    public DateTimeOffset SentAt { get; private set; }

    public static Notification ItemAssigned(Guid messageId, string recipient, string title, DateOnly? dueDate, DateTimeOffset now)
    {
        var due = dueDate is { } date ? $" It is due on {date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)}." : string.Empty;
        return Create(messageId, recipient, $"Assigned to you: {title}", $"The item \"{title}\" is now assigned to you.{due}", now);
    }

    public static Notification ItemCompleted(Guid messageId, string recipient, string title, DateTimeOffset now) =>
        Create(messageId, recipient, $"Done: {title}", $"The item \"{title}\", assigned to you, is done.", now);

    private static Notification Create(Guid messageId, string recipient, string subject, string body, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), messageId, recipient, Shorten(subject), body, now);

    private static string Shorten(string subject) =>
        subject.Length <= SubjectMaxLength ? subject : string.Concat(subject.AsSpan(0, SubjectMaxLength - 1), "…");
}
