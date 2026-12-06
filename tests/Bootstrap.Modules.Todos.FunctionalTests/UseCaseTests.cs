using System.Net.Http.Json;
using System.Reflection;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.BuildingBlocks.UseCases;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Features.Lists;
using Bootstrap.Modules.Todos.Persistence;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>The use cases as the server's own container builds them, every one of them found by reflection.</summary>
public sealed class UseCaseTests(ApiFixture api)
{
    private static readonly Assembly Todos = typeof(TodosModule).Assembly;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_endpoint_gets_the_telemetry_then_the_validation_then_the_handler()
    {
        await using var scope = api.Services.CreateAsyncScope();

        foreach (var (contract, handler) in UseCaseExtensions.HandlersOf(Todos))
        {
            Type[] expected = contract.GetGenericTypeDefinition() == typeof(ICommandHandler<,>)
                ? [typeof(CommandTelemetry<,>), typeof(CommandValidation<,>), handler]
                : [typeof(QueryTelemetry<,>), handler];
            var chain = Chain(scope.ServiceProvider.GetRequiredService(contract))
                .Select(link => link.GetType())
                .Select(type => type.IsGenericType ? type.GetGenericTypeDefinition() : type);
            Assert.Equal(expected, chain);
        }
    }

    [Fact]
    public async Task Every_query_reads_without_tracking_what_it_reads()
    {
        var created = await api.CreateClient().PostAsJsonAsync("/api/lists", new { name = "Read only" }, Ct);
        var list = (await created.Content.ReadFromJsonAsync<ListSummary>(Ct))!;
        await api.CreateClient().PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = "Read me" }, Ct);
        var queries = UseCaseExtensions.HandlersOf(Todos).Where(pair => pair.Contract.GetGenericTypeDefinition() == typeof(IQueryHandler<,>)).ToArray();

        Assert.NotEmpty(queries);
        foreach (var (contract, handler) in queries)
        {
            await using var scope = api.Services.CreateAsyncScope();
            var query = QueryFor(contract.GetGenericArguments()[0], ListId.From(list.Id));
            var handling = contract.GetMethod(nameof(IQueryHandler<,>.HandleAsync))!.Invoke(scope.ServiceProvider.GetRequiredService(contract), [query, Ct]);
            var errorOf = typeof(UseCaseTests).GetMethod(nameof(ErrorOfAsync), BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(contract.GetGenericArguments()[1]);

            Assert.Null(await (Task<Error?>)errorOf.Invoke(null, [handling])!);
            Assert.True(!scope.ServiceProvider.GetRequiredService<TodosDbContext>().ChangeTracker.Entries().Any(), $"{handler.FullName} tracks what it read");
        }
    }

    /// <summary>A query on the given list: its constructor gets the list's id, and nothing else.</summary>
    private static object QueryFor(Type query, ListId listId)
    {
        var constructor = query.GetConstructors().Single(c => c.GetParameters().All(p => p.ParameterType == typeof(ListId)));
        return constructor.Invoke([.. constructor.GetParameters().Select(_ => (object)listId)]);
    }

    private static async Task<Error?> ErrorOfAsync<TValue>(Task<Result<TValue>> handling) =>
        await handling is Error error ? error : null;

    private static IEnumerable<object> Chain(object link)
    {
        for (var current = link; ; current = ((IDecorator)current).Inner)
        {
            yield return current;
            if (current is not IDecorator)
                yield break;
        }
    }
}
