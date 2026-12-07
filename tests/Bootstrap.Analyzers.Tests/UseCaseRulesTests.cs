namespace Bootstrap.Analyzers.Tests;

public sealed class UseCaseRulesTests
{
    private const string Types = """
        namespace Bootstrap.BuildingBlocks.Results { public readonly struct Result<T> { } }
        namespace Bootstrap.BuildingBlocks.UseCases
        {
            public interface IUseCase { static abstract void AddRoutes(Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints); }
            public interface ICommand<TValue> { }
            public interface IQuery<TValue> { }
            public interface ICommandHandler<in TCommand, TValue> where TCommand : ICommand<TValue>
            { System.Threading.Tasks.Task<Bootstrap.BuildingBlocks.Results.Result<TValue>> HandleAsync(TCommand command, System.Threading.CancellationToken ct); }
            public interface IQueryHandler<in TQuery, TValue> where TQuery : IQuery<TValue>
            { System.Threading.Tasks.Task<Bootstrap.BuildingBlocks.Results.Result<TValue>> HandleAsync(TQuery query, System.Threading.CancellationToken ct); }
            [System.AttributeUsage(System.AttributeTargets.Class)] public sealed class WithoutValidatorAttribute(string why) : System.Attribute { public string Why => why; }
        }
        namespace FluentValidation { public abstract class AbstractValidator<T> { } }
        namespace Microsoft.EntityFrameworkCore
        {
            public class DbContext { public int SaveChanges() => 0; }
            public class DbSet<T> { public void Add(T entity) { } }
        }
        namespace Microsoft.AspNetCore.Routing { public interface IEndpointRouteBuilder { } }
        namespace Microsoft.AspNetCore.Builder
        {
            public sealed class RouteHandlerBuilder { public RouteHandlerBuilder WithName(string name) => this; }
            public sealed class RouteGroupBuilder : Microsoft.AspNetCore.Routing.IEndpointRouteBuilder { }
            public static class EndpointRouteBuilderExtensions
            {
                public static RouteHandlerBuilder MapGet(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string pattern, System.Delegate handler) => new();
                public static RouteHandlerBuilder MapPost(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string pattern, System.Delegate handler) => new();
                public static RouteGroupBuilder MapGroup(this Microsoft.AspNetCore.Routing.IEndpointRouteBuilder endpoints, string prefix) => new();
            }
            public static class AuthorizationEndpointConventionBuilderExtensions { public static TBuilder AllowAnonymous<TBuilder>(this TBuilder builder) => builder; }
        }
        namespace Microsoft.AspNetCore.Http { public static class TypedResults { public static object Created(string uri, object value) => value; public static object Ok(object value) => value; } }
        namespace Bootstrap.BuildingBlocks.Authorization
        {
            public sealed record Permission(string Name);
            public static class AuthorizationExtensions { public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, Permission permission) => builder; }
        }
        namespace Bootstrap.BuildingBlocks.Http
        {
            public static class IdempotencyExtensions
            {
                public static Microsoft.AspNetCore.Builder.RouteHandlerBuilder WithIdempotencyKey<TContext, TRequest>(this Microsoft.AspNetCore.Builder.RouteHandlerBuilder endpoint) => endpoint;
            }
        }
        """;

    private const string Usings = """
        using System.Threading;
        using System.Threading.Tasks;
        using Bootstrap.BuildingBlocks.Authorization;
        using Bootstrap.BuildingBlocks.Http;
        using Bootstrap.BuildingBlocks.Results;
        using Bootstrap.BuildingBlocks.UseCases;
        using Microsoft.AspNetCore.Http;
        using Microsoft.AspNetCore.Builder;
        using Microsoft.AspNetCore.Routing;
        """;

    private static Task<string[]> Run(string code, params string[] trueOptions) => RunAsync($"{Usings}\n{Types}\n{code}", trueOptions);

    private static async Task<string[]> RunAsync(string source, string[] trueOptions)
    {
        var shape = await AnalyzerRunner.DiagnosticIdsAsync(new UseCaseShapeAnalyzer(), source, "Test", [], trueOptions);
        var code = await AnalyzerRunner.DiagnosticIdsAsync(new UseCaseCodeAnalyzer(), source, "Test", [], trueOptions);
        return [.. shape.Concat(code).Order(StringComparer.Ordinal)];
    }

    private static string UseCase(string endpoint = "(Request request, ICommandHandler<Command, int> handler, CancellationToken ct) => 1",
        string body = "return Task.FromResult(default(Result<int>));", string extra = "", string space = "Bootstrap.Modules.Todos.Features.Items.UseCases",
        string route = "endpoints.MapPost(\"/items\", {0}).RequirePermission(Write)") => $$"""
        namespace {{space}}
        {
            internal sealed class AddItem : IUseCase
            {
                private static readonly Permission Write = new("lists.write");

                public static void AddRoutes(IEndpointRouteBuilder endpoints) => {{route.Replace("{0}", endpoint, StringComparison.Ordinal)}};

                internal sealed record Request(string Title);

                internal sealed record Command(string Title) : ICommand<int>;

                internal sealed class Validator : FluentValidation.AbstractValidator<Command> { }

                internal sealed class Handler : ICommandHandler<Command, int>
                {
                    public Task<Result<int>> HandleAsync(Command command, CancellationToken ct)
                    {
                        {{body}}
                    }
                }
                {{extra}}
            }
        }
        """;

    [Fact]
    public async Task A_use_case_of_the_expected_shape_is_fine()
    {
        Assert.Empty(await Run(UseCase()));
    }

    [Fact]
    public async Task A_command_may_give_back_what_it_created()
    {
        Assert.Empty(await Run(UseCase(endpoint: "(Request request, ICommandHandler<Command, int> handler, CancellationToken ct) => handler")));
    }

    [Fact]
    public async Task Two_handlers_of_one_command_are_reported()
    {
        var code = UseCase(extra: """
            internal sealed class Another : ICommandHandler<Command, int>
            {
                public Task<Result<int>> HandleAsync(Command command, CancellationToken ct) => Task.FromResult(default(Result<int>));
            }
            """);

        Assert.Equal(["CQS002", "CQS002"], await Run(code));
    }

    [Fact]
    public async Task A_command_outside_a_use_case_is_reported()
    {
        var code = """
            namespace Bootstrap.Modules.Todos.Features.Items.UseCases
            {
                [WithoutValidator("Nothing to check.")]
                internal sealed record Loose(int Id) : ICommand<int>;
            }
            """;

        Assert.Equal(["CQS003"], await Run(code));
    }

    [Fact]
    public async Task A_use_case_outside_Features_UseCases_is_reported_for_its_request_and_its_handler()
    {
        Assert.Equal(["CQS003", "CQS003"], await Run(UseCase(space: "Bootstrap.Modules.Todos.Endpoints")));
    }

    [Theory]
    [InlineData("(Microsoft.EntityFrameworkCore.DbContext db) => 1")]
    [InlineData("(System.IServiceProvider services) => 1")]
    [InlineData("(Request request, ICommandHandler<Other.Command, int> handler) => 1")]
    public async Task An_endpoint_that_injects_more_than_its_handler_is_reported(string endpoint)
    {
        var other = """
            namespace Other { [WithoutValidator("Test.")] internal sealed record Command : Bootstrap.BuildingBlocks.UseCases.ICommand<int>; }
            """;

        Assert.Contains("CQS004", await Run(UseCase(endpoint: endpoint) + other));
    }

    [Theory]
    [InlineData("(int id, string name, System.Guid key, CancellationToken ct) => 1")]
    [InlineData("(Request request) => 1")]
    public async Task An_endpoint_may_take_route_values_and_its_request(string endpoint)
    {
        Assert.Empty(await Run(UseCase(endpoint: endpoint)));
    }

    [Fact]
    public async Task A_route_mapped_outside_a_use_case_in_a_module_is_reported()
    {
        var code = """
            namespace Bootstrap.Modules.Todos
            {
                internal static class Routes
                {
                    public static void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/lists", () => 1);
                }
            }
            """;

        Assert.Equal(["CQS005"], await Run(code));
    }

    [Fact]
    public async Task A_route_mapped_by_the_building_blocks_is_fine()
    {
        var code = """
            namespace Bootstrap.BuildingBlocks.Features
            {
                internal static class Routes
                {
                    public static void Map(IEndpointRouteBuilder endpoints) => endpoints.MapGet("/api/features", () => 1);
                }
            }
            """;

        Assert.Empty(await Run(code));
    }

    [Theory]
    [InlineData("endpoints.MapPost(\"/items\", {0})")]
    [InlineData("endpoints.MapPost(\"/items\", {0}).WithName(\"AddItem\")")]
    public async Task An_endpoint_without_a_permission_is_reported(string route)
    {
        Assert.Equal(["CQS012"], await Run(UseCase(route: route)));
    }

    [Theory]
    [InlineData("endpoints.MapPost(\"/items\", {0}).WithName(\"AddItem\").RequirePermission(Write)")]
    [InlineData("endpoints.MapPost(\"/items\", {0}).AllowAnonymous()")]
    [InlineData("endpoints.MapGroup(\"/items\").RequirePermission(Write).MapPost(\"/\", {0})")]
    public async Task An_endpoint_that_declares_a_permission_or_anonymous_callers_is_fine(string route)
    {
        Assert.Empty(await Run(UseCase(route: route)));
    }

    [Fact]
    public async Task An_endpoint_that_answers_created_without_an_idempotency_key_is_reported()
    {
        var endpoint = "(Request request, ICommandHandler<Command, int> handler, CancellationToken ct) => TypedResults.Created(\"/items/1\", request)";

        Assert.Equal(["CQS013"], await Run(UseCase(endpoint: endpoint)));
    }

    [Fact]
    public async Task An_endpoint_that_answers_created_with_an_idempotency_key_is_fine()
    {
        var endpoint = "(Request request, ICommandHandler<Command, int> handler, CancellationToken ct) => TypedResults.Created(\"/items/1\", request)";
        var route = "endpoints.MapPost(\"/items\", {0}).RequirePermission(Write).WithIdempotencyKey<object, Request>()";

        Assert.Empty(await Run(UseCase(endpoint: endpoint, route: route)));
    }

    [Fact]
    public async Task An_endpoint_that_answers_ok_needs_no_idempotency_key()
    {
        Assert.Empty(await Run(UseCase(endpoint: "(Request request, ICommandHandler<Command, int> handler, CancellationToken ct) => TypedResults.Ok(request)")));
    }

    [Theory]
    [InlineData("db.SaveChanges();")]
    [InlineData("set.Add(1);")]
    public async Task A_query_handler_that_writes_is_reported(string write)
    {
        var code = $$"""
            namespace Bootstrap.Modules.Todos.Features.Lists.UseCases
            {
                internal sealed class GetLists : IUseCase
                {
                    public static void AddRoutes(IEndpointRouteBuilder endpoints) { }

                    internal sealed record Query : IQuery<int>;

                    internal sealed class Handler(Microsoft.EntityFrameworkCore.DbContext db, Microsoft.EntityFrameworkCore.DbSet<int> set) : IQueryHandler<Query, int>
                    {
                        public Task<Result<int>> HandleAsync(Query query, CancellationToken ct)
                        {
                            {{write}}
                            return Task.FromResult(default(Result<int>));
                        }
                    }
                }
            }
            """;

        Assert.Equal(["CQS006"], await Run(code));
    }

    [Theory]
    [InlineData("using var span = new System.Diagnostics.ActivitySource(\"x\").StartActivity(\"y\");")]
    [InlineData("System.Diagnostics.Activity.Current?.SetTag(\"a\", 1);")]
    [InlineData("TodosTelemetry.Count();")]
    public async Task A_handler_that_opens_a_span_or_counts_is_reported(string telemetry)
    {
        var extra = "internal static class TodosTelemetry { public static void Count() { } }";

        Assert.Contains("CQS007", await Run(UseCase(body: telemetry + " return Task.FromResult(default(Result<int>));", extra: extra)));
    }

    [Fact]
    public async Task A_handler_that_throws_is_reported()
    {
        Assert.Equal(["CQS008"], await Run(UseCase(body: "throw new System.InvalidOperationException(\"The list is full.\");")));
    }

    [Fact]
    public async Task A_command_without_a_validator_is_reported()
    {
        var code = UseCase().Replace("internal sealed class Validator : FluentValidation.AbstractValidator<Command> { }", string.Empty, StringComparison.Ordinal);

        Assert.Equal(["CQS009"], await Run(code));
    }

    [Fact]
    public async Task A_command_that_says_why_it_needs_no_validator_is_fine()
    {
        var code = UseCase()
            .Replace("internal sealed class Validator : FluentValidation.AbstractValidator<Command> { }", string.Empty, StringComparison.Ordinal)
            .Replace("internal sealed record Command", "[WithoutValidator(\"Typed ids from the route.\")] internal sealed record Command", StringComparison.Ordinal);

        Assert.Empty(await Run(code));
    }

    [Fact]
    public async Task Test_code_is_exempt()
    {
        Assert.Empty(await Run(UseCase(body: "throw new System.InvalidOperationException();"), "bootstrap_test_code"));
    }
}
