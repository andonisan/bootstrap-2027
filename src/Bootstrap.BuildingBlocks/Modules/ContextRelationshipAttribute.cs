namespace Bootstrap.BuildingBlocks.Modules;

public enum RelationshipPattern
{
    Conformist,

    AntiCorruptionLayer,

    CustomerSupplier,
}

[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class ContextRelationshipAttribute(string upstream, RelationshipPattern pattern) : Attribute
{
    public string Upstream { get; } = upstream;

    public RelationshipPattern Pattern { get; } = pattern;
}
