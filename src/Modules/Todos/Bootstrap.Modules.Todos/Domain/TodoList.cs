using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.Modules.Todos.Domain;

/// <summary>
/// The aggregate: a list and its items. Every change to an item goes through it, because one invariant, at most
/// <see cref="MaxItems"/> items, spans both; it raises the events and its row carries the concurrency token.
/// </summary>
internal sealed class TodoList : AggregateRoot
{
    public const int MaxItems = 200;

    private readonly List<Item> _items = [];

    private TodoList(ListId id, ListName name, CreatedAt createdAt)
    {
        Id = id;
        Name = name;
        CreatedAt = createdAt;
    }

    public ListId Id { get; private set; }

    public ListName Name { get; private set; }

    public CreatedAt CreatedAt { get; private set; }

    public IReadOnlyList<Item> Items => _items;

    public static TodoList Create(ListName name, CreatedAt createdAt)
    {
        var list = new TodoList(ListId.New(createdAt), name, createdAt);
        list.Raise(new ListCreated(list.Id, OccurredAt.From(createdAt.Value)));
        return list;
    }

    public Result<Item> AddItem(ItemDraft draft, CreatedAt createdAt)
    {
        if (_items.Count >= MaxItems)
            return TodosErrors.ListFull;

        var item = Item.Create(Id, draft, createdAt);
        _items.Add(item);
        Raise(new ItemAdded(Id, item.Id, OccurredAt.From(createdAt.Value)));
        if (item.Assignee is { } assignee)
            Raise(new ItemAssigned(Id, item.Id, item.Title, assignee, item.DueDate, OccurredAt.From(createdAt.Value)));
        return item;
    }

    public Item? FindItem(ItemId itemId) => _items.Find(item => item.Id == itemId);

    public Result<Item> CompleteItem(ItemId itemId, CompletedAt at) => Change(itemId, item => item.Complete(at));

    public Result<Item> ReopenItem(ItemId itemId, OccurredAt at) => Change(itemId, item => item.Reopen(at));

    public Result<Item> AssignItem(ItemId itemId, AssigneeChoice choice, OccurredAt at) => Change(itemId, item => item.AssignTo(choice.Assignee, at));

    public Result<Item> SetItemDueDate(ItemId itemId, DueDate? dueDate) => Change(itemId, item =>
    {
        item.SetDueDate(dueDate);
        return null;
    });

    /// <summary>Raises the due-soon and overdue notices its open items are owed on the day of <paramref name="at"/>.</summary>
    public void NoticeDueDates(OccurredAt at)
    {
        foreach (var notice in _items.Select(item => item.NoticeDueDate(at)).OfType<IDomainEvent>())
            Raise(notice);
    }

    private Result<Item> Change(ItemId itemId, Func<Item, IDomainEvent?> change)
    {
        if (FindItem(itemId) is not { } item)
            return TodosErrors.ItemNotFound;
        if (change(item) is { } raised)
            Raise(raised);
        return item;
    }
}
