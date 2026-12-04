using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal sealed class TodoList
{
    public const int NameMaxLength = 100;
    public const int MaxItems = 200;

    private readonly List<TodoItem> _items = [];

    private TodoList(Guid id, string name, DateTimeOffset createdAt)
    {
        Id = id;
        Name = name;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public string Name { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public IReadOnlyList<TodoItem> Items => _items;

    public static TodoList Create(string name, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), Text.Required(name, NameMaxLength, "list.name", "list name"), now);

    public TodoItem AddItem(string title, DateOnly? dueDate, string? assignee, DateTimeOffset now)
    {
        if (_items.Count >= MaxItems)
            throw new DomainRuleException("list.full", $"A list holds at most {MaxItems} items.");

        var item = TodoItem.Create(Id, title, dueDate, assignee, now);
        _items.Add(item);
        return item;
    }

    public TodoItem? FindItem(Guid itemId) => _items.Find(item => item.Id == itemId);
}
