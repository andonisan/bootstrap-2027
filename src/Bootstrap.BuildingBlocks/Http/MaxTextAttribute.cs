namespace Bootstrap.BuildingBlocks.Http;

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class MaxTextAttribute(int length) : Attribute
{
    public int Length { get; } = length;
}
