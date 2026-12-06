namespace Bootstrap.BuildingBlocks.Domain;

/// <summary>
/// Reacts in process to a domain event of its own module, once the change that raised it is saved: a module's telemetry
/// counts what happened here (Domain Probe). It runs inside the request, so it is quick and cannot fail the save.
/// </summary>
public interface IDomainEventHandler<in TEvent>
    where TEvent : IDomainEvent
{
    void Handle(TEvent domainEvent);
}
