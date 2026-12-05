using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

internal sealed record ItemAssigned(Guid ListId, Guid ItemId, string Title, string Assignee, DateOnly? DueDate, DateTimeOffset OccurredAt) : IDomainEvent;

internal sealed record ItemCompleted(Guid ListId, Guid ItemId, string Title, string? Assignee, DateTimeOffset OccurredAt) : IDomainEvent;
