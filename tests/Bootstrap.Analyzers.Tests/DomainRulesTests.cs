using Microsoft.CodeAnalysis;

namespace Bootstrap.Analyzers.Tests;

public sealed class DomainRulesTests
{
    private const string BuildingBlocks = """
        namespace Bootstrap.BuildingBlocks.Domain
        {
            public abstract class Entity { }
            public abstract class AggregateRoot : Entity { protected void Raise(IDomainEvent e) { } public void ClearDomainEvents() { } }
            public interface IDomainEvent { }
            public interface IValueObject { }
        }
        """;

    private static readonly MetadataReference BuildingBlocksReference =
        AnalyzerRunner.Compile(BuildingBlocks, "Bootstrap.BuildingBlocks", []).ToMetadataReference();

    private static Task<string[]> Run(Microsoft.CodeAnalysis.Diagnostics.DiagnosticAnalyzer analyzer, string source, bool testCode = false) =>
        AnalyzerRunner.DiagnosticIdsAsync(analyzer, source, "Bootstrap.Modules.Todos", [BuildingBlocksReference], testCode ? ["bootstrap_test_code"] : []);

    private static string InDomain(string body) => $$"""
        using System;
        using System.Collections.Generic;
        using Bootstrap.BuildingBlocks.Domain;
        namespace Bootstrap.Modules.Todos.Domain
        {
            public readonly record struct Title(string Value) : IValueObject { public bool IsLong => Value.Length > 10; }
            public enum ItemState { Open, Done }
            {{body}}
        }
        """;

    [Theory]
    [InlineData("public sealed class Item : Entity { public string Title { get; set; } = \"\"; }")]
    [InlineData("public sealed class Item : Entity { public Guid Id { get; set; } }")]
    [InlineData("public sealed class Item : Entity { public bool IsDone { get; set; } }")]
    [InlineData("public sealed class Item : Entity { public DateOnly? DueDate { get; set; } }")]
    [InlineData("public sealed class Item : Entity { internal int Count; }")]
    [InlineData("public sealed class Item : Entity { public void Rename(string title) { } }")]
    [InlineData("public sealed class Item : Entity { public DateTimeOffset At() => default; }")]
    [InlineData("public sealed class Item : Entity { public IReadOnlyList<string> Tags { get; } = []; }")]
    [InlineData("public sealed class Item : Entity { public Item(TimeSpan delay) { } }")]
    [InlineData("public sealed class Item : Entity { public decimal[] Prices { get; } = []; }")]
    [InlineData("public sealed class List : AggregateRoot { public long Version { get; set; } }")]
    [InlineData("public sealed record ItemDone(DateTime At) : IDomainEvent;")]
    public async Task A_primitive_in_an_entity_an_aggregate_or_an_event_is_reported(string type)
    {
        Assert.Contains("DDD001", await Run(new NoPrimitivesInTheDomainAnalyzer(), InDomain(type)));
    }

    [Theory]
    [InlineData("public sealed class Item : Entity { public Title Title { get; set; } public ItemState State { get; set; } }")]
    [InlineData("public sealed class Item : Entity { public const int MaxLength = 10; private string _note = \"\"; private bool Check() => _note.Length > 0; }")]
    [InlineData("public sealed class Item : Entity { public Title? Title { get; set; } public IReadOnlyList<Title> Titles { get; } = []; }")]
    [InlineData("public sealed class Item : Entity { public override string ToString() => \"item\"; public override int GetHashCode() => 1; public override bool Equals(object? o) => false; }")]
    [InlineData("public static class Rules { public static bool Check(string text) => text.Length > 0; }")]
    [InlineData("public sealed record ItemDone(Title Title, ItemState State) : IDomainEvent;")]
    [InlineData("public interface IClock { DateTimeOffset Now { get; } }")]
    public async Task Value_objects_enums_constants_private_members_and_static_helpers_are_not_reported(string type)
    {
        Assert.Empty(await Run(new NoPrimitivesInTheDomainAnalyzer(), InDomain(type)));
    }

    [Fact]
    public async Task Outside_a_domain_namespace_primitives_are_fine()
    {
        const string source = """
            namespace Bootstrap.Modules.Todos.Endpoints
            {
                public sealed record ItemView(System.Guid Id, string Title, bool IsDone);
            }
            namespace Bootstrap.Modules.Todos.Contracts
            {
                public sealed record Completion(System.Guid Id, string Title);
            }
            """;

        Assert.Empty(await Run(new NoPrimitivesInTheDomainAnalyzer(), source));
    }

    private const string Aggregate = """
        public sealed class Item : Entity
        {
            internal void Complete() { }
            public ItemState State => ItemState.Open;
            public ItemState StateAt(int hour) => ItemState.Open;
        }
        public sealed class TodoList : AggregateRoot
        {
            private readonly Item _item = new();
            public void CompleteItem() => _item.Complete();
        }
        """;

    private static string Outside(string body) => InDomain(Aggregate).TrimEnd().TrimEnd('}') + $$"""
        }
        namespace Bootstrap.Modules.Todos.Endpoints
        {
            using Bootstrap.Modules.Todos.Domain;
            static class Handler
            {
                static void Handle(Item item, TodoList list)
                {
                    {{body}}
                }
            }
        }
        """;

    [Theory]
    [InlineData("item.Complete();")]
    [InlineData("System.Action complete = item.Complete;")]
    public async Task Changing_a_child_entity_from_outside_its_aggregate_is_reported(string body)
    {
        Assert.Equal(["DDD002"], await Run(new ThroughTheAggregateRootAnalyzer(), Outside(body)));
    }

    [Theory]
    [InlineData("list.CompleteItem();")]
    [InlineData("_ = item.State; _ = item.StateAt(1);")]
    [InlineData("list.ClearDomainEvents();")]
    public async Task Going_through_the_root_and_reading_a_child_are_not_reported(string body)
    {
        Assert.Empty(await Run(new ThroughTheAggregateRootAnalyzer(), Outside(body)));
    }

    [Fact]
    public async Task Test_code_may_change_a_child_entity()
    {
        Assert.Empty(await Run(new ThroughTheAggregateRootAnalyzer(), Outside("item.Complete();"), testCode: true));
    }

    [Fact]
    public async Task A_public_mutator_on_a_child_entity_is_reported_where_it_is_declared()
    {
        var source = InDomain("public sealed class Item : Entity { public void Complete() { } public static void Helper() { } }");

        Assert.Equal(["DDD002"], await Run(new ThroughTheAggregateRootAnalyzer(), source));
    }

    [Fact]
    public async Task A_public_method_of_an_aggregate_root_is_fine()
    {
        Assert.Empty(await Run(new ThroughTheAggregateRootAnalyzer(), InDomain("public sealed class TodoList : AggregateRoot { public void Rename() { } }")));
    }
}
