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
        ItemAssigned e => new Assignment(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee.Value, e.DueDate?.Value),
        ItemCompleted e => new Completion(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee?.Value),
        ItemDueSoon e => new DueSoonNotice(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee?.Value, e.DueDate.Value),
        ItemOverdue e => new OverdueNotice(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee?.Value, e.DueDate.Value),
        _ => null,
    };
}
