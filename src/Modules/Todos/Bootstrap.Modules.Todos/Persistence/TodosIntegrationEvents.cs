using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Persistence;

/// <summary>Which domain events Todos tells other modules about, and in what shape: the contracts carry primitives, the frontier of serialization.</summary>
internal static class TodosIntegrationEvents
{
    public static IIntegrationEvent? From(IDomainEvent domainEvent) => domainEvent switch
    {
        ItemAssigned e => Assignment(e),
        ItemCompleted e => Completion(e),
        ItemDueSoon e => DueSoon(e),
        ItemOverdue e => Overdue(e),
        _ => null,
    };

    private static Assignment Assignment(ItemAssigned e) => new(
        Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee.Value, e.DueDate?.Value);

    private static Completion Completion(ItemCompleted e) => new(
        Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee?.Value);

    private static DueSoonNotice DueSoon(ItemDueSoon e) => new(
        Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee?.Value, e.DueDate.Value);

    private static OverdueNotice Overdue(ItemOverdue e) => new(
        Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee?.Value, e.DueDate.Value);
}
