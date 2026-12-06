namespace Bootstrap.BuildingBlocks.Domain;

/// <summary>
/// A value of the domain, compared by what it holds. Only a value object may expose a primitive, through its
/// <c>Value</c> (DDD001).
/// </summary>
public interface IValueObject;

/// <summary>
/// A value object that wraps one primitive and is stored as it: EF Core converts every property of the type by
/// convention (<see cref="Persistence.ValueObjectConventions"/>).
/// </summary>
public interface IValueObject<TSelf, TValue> : IValueObject
    where TSelf : struct, IValueObject<TSelf, TValue>
{
    TValue Value { get; }

    /// <summary>Rebuilds the value read from the database without its rules: only a value that passed them was saved.</summary>
    static abstract TSelf FromStore(TValue value);
}
