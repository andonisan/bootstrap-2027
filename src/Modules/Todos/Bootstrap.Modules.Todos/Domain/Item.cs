using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Todos.Domain;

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

    public DueDate? DueSoonNoticeFor { get; private set; }

    public DueDate? OverdueNoticeFor { get; private set; }

    public NudgeDay? LastNudgedOn { get; private set; }

    public ItemState State => CompletedAt is null ? ItemState.Open : ItemState.Done;

    public DueStatus DueStatusAt(TimeProvider clock) =>
        OverdueAt(OccurredAt.Now(clock)) is null ? DueStatus.OnTrack : DueStatus.Overdue;

    private DueDate? OverdueAt(OccurredAt at) =>
        State == ItemState.Open && DueDate is { } due && due.HasPassed(at) ? due : null;

    internal static Item Create(ListId listId, ItemDraft draft, CreatedAt createdAt) =>
        new(ItemId.New(createdAt), listId, draft.Title, createdAt) { DueDate = draft.DueDate, Assignee = draft.Assignee };

    internal ItemCompleted? Complete(CompletedAt at)
    {
        if (State == ItemState.Done)
            return null;
        CompletedAt = at;
        return new ItemCompleted(ListId, Id, Title, Assignee, CreatedAt, OccurredAt.From(at.Value));
    }

    internal ItemReopened? Reopen(OccurredAt at)
    {
        if (State == ItemState.Open)
            return null;
        CompletedAt = null;
        return new ItemReopened(ListId, Id, at);
    }

    internal ItemAssigned? AssignTo(Assignee? assignee, OccurredAt at)
    {
        var previous = Assignee;
        Assignee = assignee;
        return assignee is { } someone && someone != previous ? new ItemAssigned(ListId, Id, Title, someone, DueDate, at) : null;
    }

    internal void SetDueDate(DueDate? dueDate) => DueDate = dueDate;

    internal Result<ItemNudged> Nudge(OccurredAt at)
    {
        if (OverdueAt(at) is not { } due)
            return TodosErrors.ItemNotOverdue;
        if (LastNudgedOn == NudgeDay.Of(at))
            return TodosErrors.ItemNudgedToday;
        LastNudgedOn = NudgeDay.Of(at);
        return new ItemNudged(ListId, Id, Title, Assignee, due, at);
    }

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
