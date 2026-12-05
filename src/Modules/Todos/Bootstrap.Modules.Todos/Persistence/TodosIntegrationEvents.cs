using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Persistence;

/// <summary>Which domain events Todos tells other modules about, and in what shape.</summary>
internal static class TodosIntegrationEvents
{
    public static IIntegrationEvent? From(IDomainEvent domainEvent) => domainEvent switch
    {
        ItemAssigned e => new TodoItemAssigned(Guid.CreateVersion7(e.OccurredAt), e.OccurredAt, e.ListId, e.ItemId, e.Title, e.Assignee, e.DueDate),
        ItemCompleted e => new TodoItemCompleted(Guid.CreateVersion7(e.OccurredAt), e.OccurredAt, e.ListId, e.ItemId, e.Title, e.Assignee),
        _ => null,
    };
}
