using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.Modules.Todos.Contracts;

/// <summary>An open item was completed. Completing a done item again is not a new completion.</summary>
public sealed record TodoItemCompleted(
    Guid Id, DateTimeOffset OccurredAt, Guid ListId, Guid ItemId, string Title, string? Assignee) : IIntegrationEvent;
