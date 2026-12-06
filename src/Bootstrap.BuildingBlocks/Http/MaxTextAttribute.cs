namespace Bootstrap.BuildingBlocks.Http;

/// <summary>
/// How long a text field of a request may be, for the OpenAPI document only (<c>maxLength</c>). The length is the value
/// object's constant (<c>Title.MaxLength</c>), and its validator checks it through the value object's factory.
/// </summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class MaxTextAttribute(int length) : Attribute
{
    public int Length { get; } = length;
}
