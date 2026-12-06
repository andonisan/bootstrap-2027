namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>
/// The name of a use case: its span, and the <c>use_case</c> label of <c>bootstrap.use_case.duration</c>
/// (<c>todos.item.complete</c>). Every <see cref="IUseCase"/> has one; registering a handler without it fails at startup.
/// </summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class UseCaseAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>A property of a command or a query that the use case's span carries as a tag, with its value as text.</summary>
[AttributeUsage(AttributeTargets.Property, Inherited = false)]
public sealed class SpanTagAttribute(string name) : Attribute
{
    public string Name { get; } = name;
}

/// <summary>A command whose fields cannot be wrong, such as typed ids from the route: it needs no validator (CQS009), and says why.</summary>
[AttributeUsage(AttributeTargets.Class, Inherited = false)]
public sealed class WithoutValidatorAttribute(string why) : Attribute
{
    public string Why { get; } = why;
}
