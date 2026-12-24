using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal readonly record struct CreatedAt : IValueObject<CreatedAt, DateTimeOffset>
{
    private CreatedAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static CreatedAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    public static CreatedAt From(DateTimeOffset value) => new(value);

    static CreatedAt IValueObject<CreatedAt, DateTimeOffset>.FromStore(DateTimeOffset value) => new(value);

    public TimeSpan Until(CompletedAt later) => later.Value - Value;
}

internal readonly record struct CompletedAt : IValueObject<CompletedAt, DateTimeOffset>
{
    private CompletedAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static CompletedAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    public static CompletedAt From(DateTimeOffset value) => new(value);

    static CompletedAt IValueObject<CompletedAt, DateTimeOffset>.FromStore(DateTimeOffset value) => new(value);
}

internal readonly record struct OccurredAt : IValueObject
{
    private OccurredAt(DateTimeOffset value) => Value = value;

    public DateTimeOffset Value { get; }

    public static OccurredAt Now(TimeProvider clock) => new(clock.GetUtcNow());

    public static OccurredAt From(DateTimeOffset value) => new(value);
}

internal readonly record struct NudgeDay : IValueObject<NudgeDay, DateOnly>
{
    private NudgeDay(DateOnly value) => Value = value;

    public DateOnly Value { get; }

    public static NudgeDay Of(OccurredAt at) => new(DateOnly.FromDateTime(at.Value.UtcDateTime));

    static NudgeDay IValueObject<NudgeDay, DateOnly>.FromStore(DateOnly value) => new(value);
}

internal readonly record struct DueDate : IValueObject<DueDate, DateOnly>
{
    private DueDate(DateOnly value) => Value = value;

    public DateOnly Value { get; }

    public static DueDate From(DateOnly value) => new(value);

    public static DueDate? From(DateOnly? value) => value is { } day ? new DueDate(day) : null;

    static DueDate IValueObject<DueDate, DateOnly>.FromStore(DateOnly value) => new(value);

    public bool HasPassed(OccurredAt at) => DateOnly.FromDateTime(at.Value.UtcDateTime) > Value;

    public static bool operator <(DueDate left, DueDate right) => left.Value < right.Value;

    public static bool operator >(DueDate left, DueDate right) => left.Value > right.Value;
}
