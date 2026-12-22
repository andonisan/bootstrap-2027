namespace Bootstrap.BuildingBlocks.Results;

public closed record Error(string Code, string Message)
{
    public sealed record NotFound(string Code, string Message) : Error(Code, Message);

    public sealed record Conflict(string Code, string Message) : Error(Code, Message)
    {
        public object? Current { get; init; }
    }

    public sealed record Validation(string Code, string Message, string Field) : Error(Code, Message);

    public sealed record Rule(RuleCode RuleCode, string Message) : Error(RuleCode.Text, Message);
}
