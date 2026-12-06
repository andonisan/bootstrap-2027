using System.Reflection;
using Bootstrap.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>
/// Every <see cref="IValueObject{TSelf, TValue}"/> of a module is stored as the primitive it wraps, in the same column
/// type the primitive would get: a typed id is a uniqueidentifier, a title an nvarchar. Called from ConfigureConventions.
/// </summary>
public static class ValueObjectConventions
{
    public static ModelConfigurationBuilder AddValueObjects(this ModelConfigurationBuilder builder, Assembly assembly)
    {
        foreach (var type in assembly.GetTypes().Where(type => type.IsValueType && !type.IsGenericTypeDefinition))
        {
            var contract = Array.Find(type.GetInterfaces(), i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IValueObject<,>));
            if (contract is not null)
                builder.Properties(type).HaveConversion(typeof(ValueObjectConverter<,>).MakeGenericType(type, contract.GenericTypeArguments[1]));
        }
        return builder;
    }
}

public sealed class ValueObjectConverter<TSelf, TValue>() : ValueConverter<TSelf, TValue>(value => value.Value, stored => FromStore(stored))
    where TSelf : struct, IValueObject<TSelf, TValue>
{
    private static TSelf FromStore(TValue stored) => TSelf.FromStore(stored);
}
