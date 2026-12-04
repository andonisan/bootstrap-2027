namespace Bootstrap.Modules.Todos.Domain;

internal sealed class TodoItem
{
    public const int TitleMaxLength = 200;
    public const int AssigneeMaxLength = 64;

    private TodoItem(Guid id, Guid listId, string title, DateTimeOffset createdAt)
    {
        Id = id;
        ListId = listId;
        Title = title;
        CreatedAt = createdAt;
    }

    public Guid Id { get; private set; }

    public Guid ListId { get; private set; }

    public string Title { get; private set; }

    public DateOnly? DueDate { get; private set; }

    public string? Assignee { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public bool IsDone => CompletedAt is not null;

    internal static TodoItem Create(Guid listId, string title, DateOnly? dueDate, string? assignee, DateTimeOffset now) =>
        new(Guid.CreateVersion7(now), listId, Text.Required(title, TitleMaxLength, "item.title", "item title"), now)
        {
            DueDate = dueDate,
            Assignee = Text.Optional(assignee, AssigneeMaxLength, "item.assignee", "assignee"),
        };

    public void Complete(DateTimeOffset now) => CompletedAt ??= now;

    public void Reopen() => CompletedAt = null;

    public void AssignTo(string? assignee) =>
        Assignee = Text.Optional(assignee, AssigneeMaxLength, "item.assignee", "assignee");

    public void Schedule(DateOnly? dueDate) => DueDate = dueDate;

    public bool IsOverdue(DateOnly today) => !IsDone && DueDate < today;
}
