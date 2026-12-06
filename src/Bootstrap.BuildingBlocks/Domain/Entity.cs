namespace Bootstrap.BuildingBlocks.Domain;

/// <summary>
/// An object of the domain with an identity. One that is not an <see cref="AggregateRoot"/> is a child entity: it changes
/// only through its root (DDD002).
/// </summary>
public abstract class Entity;
