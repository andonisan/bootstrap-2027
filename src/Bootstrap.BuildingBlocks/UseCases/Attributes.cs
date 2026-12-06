namespace Bootstrap.BuildingBlocks.UseCases;

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class UseCaseAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class SpanTagAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class WithoutValidatorAttribute(string why) : Attribute
{
    public string Why { get; } = why;
}
