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

    public static TodoList Create(ListName name, CreatedAt createdAt) => new(ListId.New(createdAt), name, createdAt);

    public Result<Item> AddItem(ItemDraft draft, CreatedAt createdAt)
    {
        if (_items.Count >= MaxItems)
            return TodosErrors.ListFull;

        var item = Item.Create(Id, draft, createdAt);
        _items.Add(item);
        if (item.Assignee is { } assignee)
            Raise(new ItemAssigned(Id, item.Id, item.Title, assignee, item.DueDate, OccurredAt.From(createdAt.Value)));
        return item;
    }

    public Item? FindItem(ItemId itemId) => _items.Find(item => item.Id == itemId);

    public Result<Item> CompleteItem(ItemId itemId, CompletedAt at) => Change(itemId, item => item.Complete(at));

    public Result<Item> ReopenItem(ItemId itemId) => Change(itemId, item =>
    {
        item.Reopen();
        return null;
    });

    public Result<Item> AssignItem(ItemId itemId, AssigneeChoice choice, OccurredAt at) => Change(itemId, item => item.AssignTo(choice.Assignee, at));

    public Result<Item> SetItemDueDate(ItemId itemId, DueDate? dueDate) => Change(itemId, item =>
    {
        item.SetDueDate(dueDate);
        return null;
    });

    private Result<Item> Change(ItemId itemId, Func<Item, IDomainEvent?> change)
    {
        if (FindItem(itemId) is not { } item)
            return TodosErrors.ItemNotFound;
        if (change(item) is { } raised)
            Raise(raised);
        return item;
    }
}
