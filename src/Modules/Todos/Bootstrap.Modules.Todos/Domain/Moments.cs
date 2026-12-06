using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

/// <summary>When a <see cref="TodoList"/> or an <see cref="Item"/> was created.</summary>
internal readonly record struct CreatedAt : IValueObject<CreatedAt, DateTimeOffset>
{
    private CreatedAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static CreatedAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    public static CreatedAt From(DateTimeOffset value) => new(value);

    static CreatedAt IValueObject<CreatedAt, DateTimeOffset>.FromStore(DateTimeOffset value) => new(value);

    /// <summary>How long after this moment <paramref name="later"/> came.</summary>
    public TimeSpan Until(CompletedAt later) => later.Value - Value;
}

/// <summary>The moment of an <see cref="Item"/>'s <b>Completion</b>.</summary>
internal readonly record struct CompletedAt : IValueObject<CompletedAt, DateTimeOffset>
{
    private CompletedAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static CompletedAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    public static CompletedAt From(DateTimeOffset value) => new(value);

    static CompletedAt IValueObject<CompletedAt, DateTimeOffset>.FromStore(DateTimeOffset value) => new(value);
}

/// <summary>When a domain event happened. No column holds it: the outbox stores the integration event's primitives.</summary>
internal readonly record struct OccurredAt : IValueObject
{
    private OccurredAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static OccurredAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    public static OccurredAt From(DateTimeOffset value) => new(value);
}

/// <summary>
/// The <b>Due date</b> of an <see cref="Item"/>: a calendar day. It has passed once the next day has begun in UTC, so an item
/// due on 1 March is <b>Overdue</b> from 2 March at 00:00:00 UTC.
/// </summary>
internal readonly record struct DueDate : IValueObject<DueDate, DateOnly>
{
    private DueDate(DateOnly value) => Value = value;

    public DateOnly Value { get; }

    public static DueDate From(DateOnly value) => new(value);

    public static DueDate? From(DateOnly? value) => value is { } day ? new DueDate(day) : null;

    static DueDate IValueObject<DueDate, DateOnly>.FromStore(DateOnly value) => new(value);

    public bool HasPassed(TimeProvider clock) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime) > Value;

    /// <summary>Earlier than <paramref name="right"/>; EF translates it to a comparison of the stored dates.</summary>
    public static bool operator <(DueDate left, DueDate right) => left.Value < right.Value;

    public static bool operator >(DueDate left, DueDate right) => left.Value > right.Value;
}
