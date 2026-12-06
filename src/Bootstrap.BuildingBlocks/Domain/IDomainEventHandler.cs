namespace Bootstrap.BuildingBlocks.Domain;

public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    void Handle(TEvent domainEvent);
}
