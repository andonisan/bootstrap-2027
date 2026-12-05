namespace Bootstrap.BuildingBlocks.Modules;

/// <summary>
/// The context-map pattern a downstream module follows towards the module whose Contracts it references. The code shows
/// that the reference exists; this says how the downstream module treats the upstream's model.
/// </summary>
public enum RelationshipPattern
{
    /// <summary>The downstream module adopts the upstream's events as its own model, in its domain too.</summary>
    Conformist,

    /// <summary>The downstream module translates the upstream's events at its edge (its <c>Handlers</c>), and its domain never sees them.</summary>
    AntiCorruptionLayer,

    /// <summary>The upstream plans its Contracts with the downstream's needs; the translation rule is the same as an anti-corruption layer's.</summary>
    CustomerSupplier,
}

/// <summary>
/// Declares, in the downstream module's assembly, that it consumes the Published Language (the Contracts project) of
/// <see cref="Upstream"/> with <see cref="Pattern"/>. The architecture tests fail when a module references another
/// module's Contracts without declaring it, declares a relationship it does not have, or breaks the pattern's rule.
/// </summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ContextRelationshipAttribute(string upstream, RelationshipPattern pattern) : Attribute
{
    /// <summary>The upstream module's name, the folder under <c>src/Modules/</c> (<c>Todos</c>).</summary>
    public string Upstream { get; } = upstream;

    public RelationshipPattern Pattern { get; } = pattern;
}
