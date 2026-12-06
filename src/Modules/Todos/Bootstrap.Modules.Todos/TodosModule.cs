using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.Modules.Todos.Endpoints;
using Bootstrap.Modules.Todos.Features;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Modules.Todos.Telemetry;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Modules.Todos;

public sealed class TodosModule : IModule
{
    public string Name => "Todos";

    public void Add(IHostApplicationBuilder builder)
    {
        builder.AddTodosPersistence();
        builder.Services.AddOutbox<TodosDbContext>();
        builder.Services.AddSingleton<TodosTelemetry>();
        builder.Services.AddFeatureFlag(TodosFlags.DueDates);
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapTodosEndpoints();

    public Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        TodosPersistence.MigrateAsync(services, cancellationToken);

    public async Task SeedDevelopmentAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TodosDbContext>();
        var clock = scope.ServiceProvider.GetRequiredService<TimeProvider>();
        await TodosSeed.RunAsync(db, clock.GetUtcNow(), cancellationToken);
    }
}
