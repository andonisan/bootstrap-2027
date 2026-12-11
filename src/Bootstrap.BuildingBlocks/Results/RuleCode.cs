namespace Bootstrap.BuildingBlocks.Results;

public sealed record RuleCode(string Text)
{
    public string Text { get; } = Text;

    public override string ToString() => Text;
}
