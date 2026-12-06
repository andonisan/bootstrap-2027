using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;

namespace Bootstrap.Modules.Todos.Persistence;

/// <summary>Which domain events Todos tells other modules about, and in what shape: the contracts carry primitives, the frontier of serialization.</summary>
internal static class TodosIntegrationEvents
{
    // The arms create the contracts in place: tools/Bootstrap.Model reads each `DomainEvent e => new Contract(...)` as a mapping.
    public static IIntegrationEvent? From(IDomainEvent domainEvent) => domainEvent switch
    {
        ItemAssigned e => new Assignment(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, e.Assignee.Value, ValueOf(e.DueDate)),
        ItemCompleted e => new Completion(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, ValueOf(e.Assignee)),
        ItemDueSoon e => new DueSoonNotice(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, ValueOf(e.Assignee), e.DueDate.Value),
        ItemOverdue e => new OverdueNotice(
            Guid.CreateVersion7(e.OccurredAt.Value), e.OccurredAt.Value, e.ListId.Value, e.ItemId.Value, e.Title.Value, ValueOf(e.Assignee), e.DueDate.Value),
        _ => null,
    };

    private static string? ValueOf(Assignee? assignee) => assignee?.Value;

    private static DateOnly? ValueOf(DueDate? dueDate) => dueDate?.Value;
}
