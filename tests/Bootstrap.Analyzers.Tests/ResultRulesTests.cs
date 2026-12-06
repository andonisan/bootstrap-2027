namespace Bootstrap.Analyzers.Tests;

public sealed class ResultRulesTests
{
    // Result as the rules see it, by its full name; the union itself needs a C# 15 compiler the tests do not load.
    private const string Types = """
        namespace Bootstrap.BuildingBlocks.Results
        {
            public abstract record Error(string Code);
            public sealed record NotFound(string Code) : Error(Code);
            public readonly struct Result<T> { public object? Value => null; public int Kind => 0; }
        }
        namespace Microsoft.AspNetCore.Routing { public interface IEndpointRouteBuilder { } }
        namespace Microsoft.AspNetCore.Builder
        {
            public static class EndpointRouteBuilderExtensions
            {
                public static void MapGet(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string pattern, System.Delegate handler) { }
                public static void MapPost(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string pattern, System.Delegate handler) { }
            }
        }
        """;

    private static Task<string[]> Run(string body) =>
        AnalyzerRunner.DiagnosticIdsAsync(new ResultAnalyzer(), $$"""
            using System.Threading.Tasks;
            using Bootstrap.BuildingBlocks.Results;
            using Microsoft.AspNetCore.Builder;
            using Microsoft.AspNetCore.Routing;
            {{Types}}
            static class Code
            {
                static Result<int> Find() => default;
                static Task<Result<int>> FindAsync() => Task.FromResult(default(Result<int>));
                static int Number() => 1;
                static void Run(IEndpointRouteBuilder app, Result<int> result, int number)
                {
                    {{body}}
                }
            }
            """);

    [Theory]
    [InlineData("_ = result switch { { Kind: 1 } => 1, _ => 0 };")]
    [InlineData("_ = result switch { var r => 0 };")]
    [InlineData("switch (result) { case { Kind: 1 }: break; default: break; }")]
    [InlineData("switch (result) { case var r: break; }")]
    public async Task A_switch_over_a_result_with_a_catch_all_arm_is_reported(string body)
    {
        Assert.Equal(["CQS010"], await Run(body));
    }

    [Theory]
    [InlineData("_ = result switch { { Kind: 1 } => 1, { Kind: 2 } => 2, { } => 0 };")]
    [InlineData("_ = number switch { 1 => 1, _ => 0 };")]
    [InlineData("_ = result.Value switch { int v => v, _ => 0 };")]
    [InlineData("switch (number) { default: break; }")]
    public async Task A_switch_that_names_its_cases_or_is_not_over_a_result_is_fine(string body)
    {
        Assert.Empty(await Run(body));
    }

    [Theory]
    [InlineData("app.MapGet(\"/\", () => Find());")]
    [InlineData("app.MapGet(\"/\", async () => await FindAsync());")]
    [InlineData("app.MapPost(\"/\", FindAsync);")]
    [InlineData("app.MapGet(\"/\", (System.Func<Result<int>>)Find);")]
    public async Task An_endpoint_that_returns_a_result_is_reported(string body)
    {
        Assert.Equal(["CQS011"], await Run(body));
    }

    [Theory]
    [InlineData("app.MapGet(\"/\", () => Number());")]
    [InlineData("app.MapGet(\"/\", Number);")]
    [InlineData("app.MapGet(\"/\", () => Find().Value);")]
    public async Task An_endpoint_that_translates_its_result_is_fine(string body)
    {
        Assert.Empty(await Run(body));
    }
}
