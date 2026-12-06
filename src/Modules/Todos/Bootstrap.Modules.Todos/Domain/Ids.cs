using System.Diagnostics.CodeAnalysis;
using Bootstrap.BuildingBlocks.Domain;

namespace Bootstrap.Modules.Todos.Domain;

/// <summary>The id of a <see cref="TodoList"/>: a version 7 Guid, ordered by when the list was created.</summary>
internal readonly record struct ListId : IValueObject<ListId, Guid>, IParsable<ListId>
{
    private ListId(Guid value) => Value = value;

    public Guid Value { get; }

    public static ListId New(CreatedAt createdAt) => new(Guid.CreateVersion7(createdAt.Value));

    public static ListId From(Guid value) => new(value);

    static ListId IValueObject<ListId, Guid>.FromStore(Guid value) => new(value);

    public static ListId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out ListId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new ListId(value);
        return parsed;
    }

    public override string ToString() => Value.ToString();
}

/// <summary>The id of an <see cref="Item"/>: a version 7 Guid, ordered by when the item was added.</summary>
internal readonly record struct ItemId : IValueObject<ItemId, Guid>, IParsable<ItemId>
{
    private ItemId(Guid value) => Value = value;

    public Guid Value { get; }

    public static ItemId New(CreatedAt createdAt) => new(Guid.CreateVersion7(createdAt.Value));

    public static ItemId From(Guid value) => new(value);

    static ItemId IValueObject<ItemId, Guid>.FromStore(Guid value) => new(value);

    public static ItemId Parse(string s, IFormatProvider? provider) => new(Guid.Parse(s, provider));

    public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, out ItemId result)
    {
        var parsed = Guid.TryParse(s, provider, out var value);
        result = new ItemId(value);
        return parsed;
    }

    public override string ToString() => Value.ToString();
}
