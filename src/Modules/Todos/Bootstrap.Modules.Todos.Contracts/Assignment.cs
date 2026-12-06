using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.Modules.Todos.Contracts;

/// <summary>An item got an assignee, either when it is added with one or when the assignee changes to someone else.</summary>
public sealed record Assignment(
    Guid Id, DateTimeOffset OccurredAt, Guid ListId, Guid ItemId, string Title, string Assignee, DateOnly? DueDate) : IIntegrationEvent
{
    string? IIntegrationEvent.OrderingKey => ItemId.ToString();
}
