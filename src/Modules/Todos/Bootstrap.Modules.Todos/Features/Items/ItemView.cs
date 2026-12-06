using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Features.Items;

/// <summary>An item as the API answers it, with whether it is overdue today.</summary>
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
