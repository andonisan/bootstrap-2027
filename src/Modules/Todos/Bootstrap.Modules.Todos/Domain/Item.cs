using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

/// <summary>
/// One thing to do in a <see cref="TodoList"/>. A child entity: it changes only through its list (DDD002), which raises the
/// events its changes return.
/// </summary>
internal sealed class Item : Entity
{
    private Item(ItemId id, ListId listId, Title title, CreatedAt createdAt)
    {
        Id = id;
        ListId = listId;
        Title = title;
        CreatedAt = createdAt;
    }

    public ItemId Id { get; private set; }

    public ListId ListId { get; private set; }

    public Title Title { get; private set; }

    public DueDate? DueDate { get; private set; }

    public Assignee? Assignee { get; private set; }

    public CreatedAt CreatedAt { get; private set; }

    public CompletedAt? CompletedAt { get; private set; }

    /// <summary>The due date the item was last said to be due soon for: once per due date.</summary>
    public DueDate? DueSoonNoticeFor { get; private set; }

    /// <summary>The due date the item was last said to be overdue for: once per due date.</summary>
    public DueDate? OverdueNoticeFor { get; private set; }

    public ItemState State => CompletedAt is null ? ItemState.Open : ItemState.Done;

    public DueStatus DueStatusAt(TimeProvider clock) =>
        State == ItemState.Open && DueDate is { } due && due.HasPassed(clock) ? DueStatus.Overdue : DueStatus.OnTrack;

    internal static Item Create(ListId listId, ItemDraft draft, CreatedAt createdAt) =>
        new(ItemId.New(createdAt), listId, draft.Title, createdAt) { DueDate = draft.DueDate, Assignee = draft.Assignee };

    /// <summary>Completes an open item; a done one stays as it was, and there is no new completion.</summary>
    internal ItemCompleted? Complete(CompletedAt at)
    {
        if (State == ItemState.Done)
            return null;
        CompletedAt = at;
        return new ItemCompleted(ListId, Id, Title, Assignee, CreatedAt, OccurredAt.From(at.Value));
    }

    /// <summary>Reopens a done item; an open one stays as it was, and nothing is reopened.</summary>
    internal ItemReopened? Reopen(OccurredAt at)
    {
        if (State == ItemState.Open)
            return null;
        CompletedAt = null;
        return new ItemReopened(ListId, Id, at);
    }

    /// <summary>Sets or clears the assignee. Only someone new is an assignment.</summary>
    internal ItemAssigned? AssignTo(Assignee? assignee, OccurredAt at)
    {
        var previous = Assignee;
        Assignee = assignee;
        return assignee is { } someone && someone != previous ? new ItemAssigned(ListId, Id, Title, someone, DueDate, at) : null;
    }

    internal void SetDueDate(DueDate? dueDate) => DueDate = dueDate;

    /// <summary>
    /// The notice an open item is owed on the day of <paramref name="at"/>: overdue once its due date has passed, due soon on
    /// the day before and on the day itself. Each notice is given once per due date, so a new due date gets its own.
    /// </summary>
    internal IDomainEvent? NoticeDueDate(OccurredAt at)
    {
        var today = DateOnly.FromDateTime(at.Value.UtcDateTime);
        if (State == ItemState.Done || DueDate is not { } due)
            return null;
        if (due.Value < today)
            return NoticeOverdue(due, at);
        return due.Value > today.AddDays(1) ? null : NoticeDueSoon(due, at);
    }

    private ItemOverdue? NoticeOverdue(DueDate due, OccurredAt at)
    {
        if (OverdueNoticeFor == due)
            return null;
        OverdueNoticeFor = due;
        return new ItemOverdue(ListId, Id, Title, Assignee, due, at);
    }

    private ItemDueSoon? NoticeDueSoon(DueDate due, OccurredAt at)
    {
        if (DueSoonNoticeFor == due)
            return null;
        DueSoonNoticeFor = due;
        return new ItemDueSoon(ListId, Id, Title, Assignee, due, at);
    }
}
