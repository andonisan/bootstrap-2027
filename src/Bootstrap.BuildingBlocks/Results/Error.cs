namespace Bootstrap.BuildingBlocks.Results;

/// <summary>
/// An expected failure, closed to these four kinds, so a switch over an error needs no discard arm. <see cref="Code"/>
/// is a constant <c>{entity}.{description}</c> (<c>list.full</c>) that names the failure in a ProblemDetails type,
/// a metric label and a log; <see cref="Message"/> says it to a person.
/// </summary>
public closed record Error(string Code, string Message)
{
    /// <summary>What the request names does not exist: 404.</summary>
    public sealed record NotFound(string Code, string Message) : Error(Code, Message);

    /// <summary>
    /// Someone else changed the same thing first: 409. <see cref="Current"/>, when set, is what the thing looks like now,
    /// so the caller can show it and decide again without another request.
    /// </summary>
    public sealed record Conflict(string Code, string Message) : Error(Code, Message)
    {
        public object? Current { get; init; }
    }

    /// <summary>A field of the request is wrong before the domain looks at it: 400, as a ValidationProblem on <see cref="Field"/>.</summary>
    public sealed record Validation(string Code, string Message, string Field) : Error(Code, Message);

    /// <summary>A rule of the domain refuses the change: 422, with the code in the ProblemDetails type.</summary>
    public sealed record Rule(string Code, string Message) : Error(Code, Message);
}
