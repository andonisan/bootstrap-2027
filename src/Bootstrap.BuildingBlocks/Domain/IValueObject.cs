namespace Bootstrap.BuildingBlocks.Domain;

public interface IValueObject;

public interface IValueObject<TSelf, TValue> : IValueObject
    where TSelf : struct, IValueObject<TSelf, TValue>
{
    TValue Value { get; }

    static abstract TSelf FromStore(TValue value);
}
