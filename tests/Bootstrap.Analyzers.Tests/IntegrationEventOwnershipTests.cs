using Microsoft.CodeAnalysis;

namespace Bootstrap.Analyzers.Tests;

public sealed class IntegrationEventOwnershipTests
{
    private const string BuildingBlocks = """
        namespace Bootstrap.BuildingBlocks.Messaging
        {
            public interface IIntegrationEvent { System.Guid Id { get; } }
        }
        """;

    private const string TodosContracts = """
        namespace Bootstrap.Modules.Todos.Contracts
        {
            public sealed record ItemDone(System.Guid Id, string Title) : Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent;
            public sealed record NotAnEvent(string Title);
            public static class Events
            {
                public static ItemDone Done(string title) => new(System.Guid.NewGuid(), title);
            }
        }
        """;

    private static readonly MetadataReference BuildingBlocksReference =
        AnalyzerRunner.Compile(BuildingBlocks, "Bootstrap.BuildingBlocks", []).ToMetadataReference();

    private static readonly MetadataReference ContractsReference =
        AnalyzerRunner.Compile(TodosContracts, "Bootstrap.Modules.Todos.Contracts", [BuildingBlocksReference]).ToMetadataReference();

    private static Task<string[]> Run(string source, string assembly, bool testCode = false) =>
        AnalyzerRunner.DiagnosticIdsAsync(new IntegrationEventOwnershipAnalyzer(), source, assembly,
            [BuildingBlocksReference, ContractsReference], testCode ? ["bootstrap_test_code"] : []);

    private static string Code(string body) => $$"""
        using System;
        using Bootstrap.Modules.Todos.Contracts;
        static class C
        {
            static object M(ItemDone done) => {{body}};
        }
        """;

    [Theory]
    [InlineData("new ItemDone(Guid.NewGuid(), \"Door\")")]
    [InlineData("done with { Title = \"Window\" }")]
    [InlineData("(ItemDone)new(Guid.NewGuid(), \"Door\")")]
    public async Task Another_module_that_creates_or_copies_an_event_is_reported(string body)
    {
        Assert.Equal(["BOOT003"], await Run(Code(body), "Bootstrap.Modules.Notifications"));
    }

    [Theory]
    [InlineData("Bootstrap.Modules.Todos")]
    [InlineData("Bootstrap.Modules.Todos.Contracts")]
    public async Task The_owning_module_and_its_contracts_may_create_it(string assembly)
    {
        Assert.Empty(await Run(Code("new ItemDone(Guid.NewGuid(), \"Door\") with { Title = \"Window\" }"), assembly));
    }

    [Theory]
    [InlineData("done")]
    [InlineData("Events.Done(\"Door\")")]
    [InlineData("new NotAnEvent(\"Door\")")]
    [InlineData("new Uri(\"https://example.com\")")]
    public async Task Receiving_passing_on_or_creating_other_types_is_not_reported(string body)
    {
        Assert.Empty(await Run(Code(body), "Bootstrap.Modules.Notifications"));
    }

    [Fact]
    public async Task Test_code_may_create_another_module_s_events()
    {
        Assert.Empty(await Run(Code("new ItemDone(Guid.NewGuid(), \"Door\")"), "Bootstrap.UnitTests", testCode: true));
    }

    [Fact]
    public async Task The_message_names_the_event_and_its_owner()
    {
        var diagnostic = Assert.Single(await AnalyzerRunner.DiagnosticsAsync(new IntegrationEventOwnershipAnalyzer(),
            Code("done with { }"), "Bootstrap.Modules.Notifications", [BuildingBlocksReference, ContractsReference], []));

        Assert.Equal(
            "This copies 'ItemDone', an integration event of Bootstrap.Modules.Todos; only that module publishes it, and other modules receive it from the outbox",
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("Bootstrap.Modules.Notifications")]
    [InlineData("Bootstrap.BuildingBlocks.Extra")]
    public async Task An_event_declared_outside_a_contracts_project_is_reported(string assembly)
    {
        const string source = "public sealed record Local(System.Guid Id) : Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent;";

        Assert.Equal(["BOOT003"], await Run(source, assembly));
    }

    [Theory]
    [InlineData("public abstract record Base(System.Guid Id) : Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent;", "Bootstrap.Modules.Notifications", false)]
    [InlineData("public interface ILocal : Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent;", "Bootstrap.Modules.Notifications", false)]
    [InlineData("public sealed record Local(System.Guid Id) : Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent;", "Bootstrap.Modules.Orders.Contracts", false)]
    [InlineData("public sealed record Local(System.Guid Id) : Bootstrap.BuildingBlocks.Messaging.IIntegrationEvent;", "Bootstrap.UnitTests", true)]
    [InlineData("public sealed record Local(System.Guid Id);", "Bootstrap.Modules.Notifications", false)]
    public async Task Abstract_types_interfaces_contracts_and_tests_may_declare_one(string source, string assembly, bool testCode)
    {
        Assert.Empty(await Run(source, assembly, testCode));
    }

    [Fact]
    public async Task Without_the_building_blocks_the_rule_has_nothing_to_check()
    {
        Assert.Empty(await AnalyzerRunner.DiagnosticIdsAsync(new IntegrationEventOwnershipAnalyzer(), "public sealed record Local(System.Guid Id);"));
    }
}
