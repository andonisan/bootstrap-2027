using Microsoft.CodeAnalysis.Diagnostics;

namespace Bootstrap.Analyzers.Tests;

public sealed class RuleCodeTests
{
    private const string Types = """
        using System.Collections.Generic;
        using System.Diagnostics.Metrics;
        using Bootstrap.BuildingBlocks.Results;
        namespace Bootstrap.BuildingBlocks.Results
        {
            public sealed record RuleCode(string Text) { public string Text { get; } = Text; }
        }
        namespace Bootstrap.Modules.Todos
        {
        """;

    private static Task<string[]> Run(DiagnosticAnalyzer analyzer, string code, params string[] trueOptions) =>
        AnalyzerRunner.DiagnosticIdsAsync(analyzer, $"{Types}\n{code}\n}}", "Test", [], trueOptions);

    [Theory]
    [InlineData("public static readonly RuleCode ListFull = new(\"list.full\");")]
    [InlineData("private const string Code = \"list.full\"; public static readonly RuleCode ListFull = new RuleCode(Code);")]
    public async Task A_rule_code_in_a_static_readonly_field_from_a_constant_is_fine(string member)
    {
        Assert.Empty(await Run(new RuleCodeAnalyzer(), $"public static class Rules {{ {member} }}"));
    }

    [Theory]
    [InlineData("public static RuleCode ListFull = new(\"list.full\");")]
    [InlineData("public readonly RuleCode ListFull = new(\"list.full\");")]
    [InlineData("public static RuleCode ListFull => new(\"list.full\");")]
    [InlineData("public static RuleCode Of(string text) => new(text);")]
    [InlineData("public static readonly string Text = \"list.full\"; public static readonly RuleCode ListFull = new(Text);")]
    [InlineData("public static readonly RuleCode ListFull = new(\"list.full\"); public static RuleCode Copy() => ListFull with { };")]
    public async Task A_rule_code_made_anywhere_else_is_reported(string member)
    {
        Assert.Equal(["CQS017"], await Run(new RuleCodeAnalyzer(), $"public sealed class Rules {{ {member} }}"));
    }

    [Fact]
    public async Task Test_code_may_make_a_rule_code_anywhere()
    {
        Assert.Empty(await Run(new RuleCodeAnalyzer(), "public static class Rules { public static RuleCode Of(string text) => new(text); }", "bootstrap_test_code"));
    }

    private static string Count(string label) => $$"""
        public sealed class Probe
        {
            private readonly Counter<long> _counter = new Meter("m").CreateCounter<long>("c");
            public void Refused(RuleCode rule, string userText) => _counter.Add(1, new KeyValuePair<string, object?>("rule", {{label}}));
        }
        """;

    [Fact]
    public async Task The_text_of_a_rule_code_is_a_label_from_the_code()
    {
        Assert.Empty(await Run(new TelemetryValuesAnalyzer(), Count("rule.Text")));
    }

    [Theory]
    [InlineData("userText")]
    [InlineData("rule.Text + userText")]
    [InlineData("rule.ToString()")]
    public async Task Anything_else_about_a_rule_is_still_reported(string label)
    {
        Assert.Equal(["BOOT006"], await Run(new TelemetryValuesAnalyzer(), Count(label)));
    }
}
