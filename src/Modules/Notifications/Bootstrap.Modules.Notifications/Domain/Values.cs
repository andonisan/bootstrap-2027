using System.Globalization;
using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Notifications.Domain;

internal readonly record struct NotificationId : IValueObject<NotificationId, Guid>
{
    private NotificationId(Guid value) => Value = value;

    public Guid Value { get; }

    public static NotificationId New(SentAt sentAt) => new(Guid.CreateVersion7(sentAt.Value));

    static NotificationId IValueObject<NotificationId, Guid>.FromStore(Guid value) => new(value);
}

internal readonly record struct MessageId : IValueObject<MessageId, Guid>
{
    private MessageId(Guid value) => Value = value;

    public Guid Value { get; }

    public static MessageId From(Guid value) => new(value);

    static MessageId IValueObject<MessageId, Guid>.FromStore(Guid value) => new(value);
}

internal readonly record struct SentAt : IValueObject<SentAt, DateTimeOffset>
{
    private SentAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static SentAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    static SentAt IValueObject<SentAt, DateTimeOffset>.FromStore(DateTimeOffset value) => new(value);
}

internal readonly record struct Subject : IValueObject<Subject, string>
{
    public const int MaxLength = 300;

    private Subject(string value) => Value = value;

    public string Value { get; }

    public static Subject From(string text) =>
        new(text.Length <= MaxLength ? text : string.Concat(text.AsSpan(0, MaxLength - 1), "…"));

    static Subject IValueObject<Subject, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}

internal readonly record struct Body : IValueObject<Body, string>
{
    private Body(string value) => Value = value;

    public string Value { get; }

    public static Body AssignedFor(ItemMention item)
    {
        var due = item.DueDate is { } date ? $" It is due on {date.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture)}." : string.Empty;
        return new($"The item \"{item.Title}\" is now assigned to you.{due}");
    }

    public static Body DueSoonFor(DueMention item) => new($"The item \"{item.Title}\", assigned to you, is due on {item.Day}.");

    public static Body OverdueFor(DueMention item) => new($"The item \"{item.Title}\", assigned to you, was due on {item.Day} and is not done.");

    public static Body NudgedFor(DueMention item) => new($"Someone is waiting for the item \"{item.Title}\", assigned to you. It was due on {item.Day}.");

    public static Body CompletedFor(ItemMention item) => new($"The item \"{item.Title}\", assigned to you, is done.");

    static Body IValueObject<Body, string>.FromStore(string value) => new(value);

    public override string ToString() => Value;
}

internal readonly record struct DueMention(string Title, DateOnly DueDate) : IValueObject
{
    public string Day => DueDate.ToString("MMMM d, yyyy", CultureInfo.InvariantCulture);
}

internal readonly record struct ItemMention(string Title, DateOnly? DueDate) : IValueObject;
