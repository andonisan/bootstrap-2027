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
        return new ItemCompleted(ListId, Id, Title, Assignee, OccurredAt.From(at.Value));
    }

    internal void Reopen() => CompletedAt = null;

    /// <summary>Sets or clears the assignee. Only someone new is an assignment.</summary>
    internal ItemAssigned? AssignTo(Assignee? assignee, OccurredAt at)
    {
        var changed = assignee is not null && assignee != Assignee;
        Assignee = assignee;
        return changed ? new ItemAssigned(ListId, Id, Title, assignee!.Value, DueDate, at) : null;
    }

    internal void SetDueDate(DueDate? dueDate) => DueDate = dueDate;
}
