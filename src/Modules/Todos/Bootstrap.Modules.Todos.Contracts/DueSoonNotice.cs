using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.Modules.Todos.Contracts;

/// <summary>An open item is due today or tomorrow: sent once per due date.</summary>
public sealed record DueSoonNotice(
    Guid Id, DateTimeOffset OccurredAt, Guid ListId, Guid ItemId, string Title, string? Assignee, DateOnly DueDate) : IIntegrationEvent
{
    string? IIntegrationEvent.OrderingKey => ItemId.ToString();
}
