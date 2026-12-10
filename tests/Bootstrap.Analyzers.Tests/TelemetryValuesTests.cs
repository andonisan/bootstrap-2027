namespace Bootstrap.Analyzers.Tests;

public sealed class TelemetryValuesTests
{
    private const string Types = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics;
        using System.Diagnostics.Metrics;
        using Bootstrap.BuildingBlocks.Domain;
        using Bootstrap.BuildingBlocks.UseCases;
        namespace Bootstrap.BuildingBlocks.UseCases
        {
            [AttributeUsage(AttributeTargets.Property)] public sealed class SpanTagAttribute(string name) : Attribute { public string Name => name; }
        }
        namespace Bootstrap.BuildingBlocks.Domain
        {
            public interface IValueObject { }
            public interface IValueObject<TSelf, TValue> : IValueObject where TSelf : struct, IValueObject<TSelf, TValue> { TValue Value { get; } }
        }
        namespace Bootstrap.Modules.Todos
        {
            public readonly record struct ListId(Guid Value) : IValueObject<ListId, Guid>;
            public readonly record struct FlagKey(string Value) : IValueObject<FlagKey, string>;
            public readonly record struct Title(string Value) : IValueObject<Title, string>;
            public readonly record struct Wrapped(Guid Value) : IValueObject;
            public enum Outcome { Ok, Failed }
        """;

    private static Task<string[]> Run(string code) =>
        AnalyzerRunner.DiagnosticIdsAsync(new TelemetryValuesAnalyzer(), $"{Types}\n{code}\n}}");

    [Theory]
    [InlineData("ListId")]
    [InlineData("ListId?")]
    [InlineData("FlagKey")]
    [InlineData("Guid")]
    [InlineData("Outcome")]
    public async Task A_span_tag_of_an_id_or_an_enum_is_fine(string type)
    {
        Assert.Empty(await Run($"public sealed record Command([property: SpanTag(\"todos.list.id\")] {type} Id);"));
    }

    [Theory]
    [InlineData("string")]
    [InlineData("Title")]
    [InlineData("Wrapped")]
    [InlineData("int")]
    public async Task A_span_tag_of_text_or_another_value_object_is_reported(string type)
    {
        Assert.Equal(["CQS014"], await Run($"public sealed record Command([property: SpanTag(\"todos.list.id\")] {type} Id);"));
    }

    [Fact]
    public async Task A_span_tag_on_a_computed_property_is_checked_too()
    {
        Assert.Equal(["CQS014"], await Run("""
            public sealed record Command(string Key) { [SpanTag("flags.flag.key")] public string Tagged => Key; public string Untagged => Key; }
            """));
    }

    private static string Measure(string call) => $$"""
        public sealed class Probe
        {
            private const string Kind = "list";
            private readonly Counter<long> _counter = new Meter("m").CreateCounter<long>("c");
            private readonly Histogram<double> _histogram = new Meter("m").CreateHistogram<double>("h");
            private readonly UpDownCounter<int> _upDown = new Meter("m").CreateUpDownCounter<int>("u");
            public void Measure(string userText, Outcome outcome, KeyValuePair<string, object?> pair, TagList list) { {{call}}; }
        }
        """;

    [Theory]
    [InlineData("_counter.Add(1)")]
    [InlineData("_counter.Add(1, new KeyValuePair<string, object?>(\"kind\", \"list\"))")]
    [InlineData("_counter.Add(1, new KeyValuePair<string, object?>(\"kind\", Kind), new KeyValuePair<string, object?>(\"outcome\", outcome))")]
    [InlineData("_histogram.Record(1.5, new KeyValuePair<string, object?>(\"kind\", nameof(Probe)))")]
    [InlineData("_histogram.Record(1.5, KeyValuePair.Create<string, object?>(\"kind\", Outcome.Ok))")]
    [InlineData("_upDown.Add(1, new TagList { { \"kind\", Kind } })")]
    [InlineData("_counter.Add(1, new KeyValuePair<string, object?>[0])")]
    public async Task A_label_whose_value_comes_from_the_code_is_fine(string call)
    {
        Assert.Empty(await Run(Measure(call)));
    }

    [Theory]
    [InlineData("_counter.Add(1, new KeyValuePair<string, object?>(\"user\", userText))")]
    [InlineData("_counter.Add(1, new KeyValuePair<string, object?>(\"kind\", Kind), new KeyValuePair<string, object?>(\"user\", userText))")]
    [InlineData("_histogram.Record(1.5, KeyValuePair.Create<string, object?>(\"user\", userText))")]
    [InlineData("_upDown.Add(1, new TagList { { \"user\", userText } })")]
    [InlineData("_counter.Add(1, pair)")]
    [InlineData("_counter.Add(1, list)")]
    public async Task A_label_whose_value_the_code_cannot_vouch_for_is_reported(string call)
    {
        Assert.Equal(["BOOT006"], await Run(Measure(call)));
    }

    private static string Computed(string body) => $$"""
        public class Probe
        {
            private const string Ok = "ok";
            private static readonly string Name = typeof(Probe).Name;
            private readonly Histogram<double> _histogram = new Meter("m").CreateHistogram<double>("h");
            public string Text { get; set; } = "";
            public virtual string Overridable() => Ok;
            private static string Label(int code) => code switch { 1 => "not_found", 2 => "conflict", _ => throw new ArgumentOutOfRangeException(nameof(code)) };
            private string Outcome(bool failed, int code) { if (!failed) return Ok; return Label(code); }
            private static string Echo(string text) => text;
            public void Measure(string userText, bool failed, int code) { {{body}} }
        }
        """;

    [Theory]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"use_case\", Name));")]
    [InlineData("var name = Name; _histogram.Record(1, new KeyValuePair<string, object?>(\"use_case\", name));")]
    [InlineData("var outcome = \"exception\"; outcome = Outcome(failed, code); _histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", outcome));")]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", failed ? Label(code) : Ok));")]
    public async Task A_label_the_code_computes_from_its_own_constants_is_fine(string body)
    {
        Assert.Empty(await Run(Computed(body)));
    }

    [Theory]
    [InlineData("var outcome = \"exception\"; outcome = userText; _histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", outcome));")]
    [InlineData("var outcome = Ok; outcome += userText; _histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", outcome));")]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", Echo(userText)));")]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", failed ? userText : Ok));")]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", Text));")]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", Overridable()));")]
    [InlineData("_histogram.Record(1, new KeyValuePair<string, object?>(\"outcome\", userText.ToUpperInvariant()));")]
    public async Task A_label_that_reaches_a_parameter_or_a_property_is_still_reported(string body)
    {
        Assert.Equal(["BOOT006"], await Run(Computed(body)));
    }

    [Fact]
    public async Task An_Add_of_something_else_than_an_instrument_is_not_checked()
    {
        Assert.Empty(await Run(Measure("new List<string>().Add(userText)")));
    }
}
