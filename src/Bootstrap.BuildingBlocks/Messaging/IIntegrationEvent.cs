namespace Bootstrap.BuildingBlocks.Messaging;

public interface IIntegrationEvent
{
    Guid Id { get; }

    DateTimeOffset OccurredAt { get; }

    string? OrderingKey => null;
}
