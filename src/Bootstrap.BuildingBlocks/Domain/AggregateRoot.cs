namespace Bootstrap.BuildingBlocks.Domain;

/// <summary>
/// The entity a change goes through: it holds the invariants of the entities under it, raises the domain events of
/// the whole aggregate and is the unit a save checks for concurrent changes.
/// </summary>
public abstract class AggregateRoot : Entity
{
    private readonly List<IDomainEvent> _domainEvents = [];

    public IReadOnlyList<IDomainEvent> DomainEvents => _domainEvents;

    protected void Raise(IDomainEvent domainEvent) => _domainEvents.Add(domainEvent);

    public void ClearDomainEvents() => _domainEvents.Clear();
}
