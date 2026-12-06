using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Endpoints;

internal sealed record ListSummary(Guid Id, string Name, int ItemCount, int DoneCount);

internal sealed record ListDetails(Guid Id, string Name, IReadOnlyList<ItemView> Items);

internal sealed record ItemView(
    Guid Id,
    string Title,
    DateOnly? DueDate,
    string? Assignee,
    bool IsDone,
    DateTimeOffset? CompletedAt,
    bool IsOverdue)
{
    public static ItemView From(Item item, TimeProvider clock) =>
        new(item.Id.Value, item.Title.Value, item.DueDate?.Value, item.Assignee?.Value, item.State == ItemState.Done, item.CompletedAt?.Value,
            item.DueStatusAt(clock) == DueStatus.Overdue);
}
