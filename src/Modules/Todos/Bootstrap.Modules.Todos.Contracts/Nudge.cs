using System.ComponentModel;
using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.Modules.Todos.Contracts;

[Description("Someone nudged the assignee of an overdue item: sent at most once a day per item.")]
public sealed record Nudge(
    Guid Id, DateTimeOffset OccurredAt, Guid ListId, Guid ItemId, string Title, string? Assignee, DateOnly DueDate) : IIntegrationEvent
{
    string? IIntegrationEvent.OrderingKey => ItemId.ToString();
}
