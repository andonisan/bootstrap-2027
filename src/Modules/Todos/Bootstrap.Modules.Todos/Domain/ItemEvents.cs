using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal sealed record ItemAssigned(ListId ListId, ItemId ItemId, Title Title, Assignee Assignee, DueDate? DueDate, OccurredAt OccurredAt) : IDomainEvent;

internal sealed record ItemCompleted(ListId ListId, ItemId ItemId, Title Title, Assignee? Assignee, OccurredAt OccurredAt) : IDomainEvent;
