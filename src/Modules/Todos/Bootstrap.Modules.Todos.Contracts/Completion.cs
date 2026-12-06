using System.ComponentModel;
using Bootstrap.BuildingBlocks.Messaging;

namespace Bootstrap.Modules.Todos.Contracts;

[Description("An open item was completed. Completing a done item again is not a new completion.")]
public sealed record Completion(
    Guid Id, DateTimeOffset OccurredAt, Guid ListId, Guid ItemId, string Title, string? Assignee) : IIntegrationEvent
{
    string? IIntegrationEvent.OrderingKey => ItemId.ToString();
}
