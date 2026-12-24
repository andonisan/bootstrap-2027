using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Messaging;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.UseCases;
using Bootstrap.Modules.Todos.Features;
using Bootstrap.Modules.Todos.Domain;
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
        builder.Services.AddHostedService<DueDateNotices>();
        builder.Services.AddSingleton<TodosTelemetry>();
        builder.Services.AddFeatureFlag(TodosFlags.DueDates).AddFeatureFlag(TodosFlags.LiveRefresh).AddFeatureFlag(TodosFlags.HideCompleted);
        builder.Services.AddPermission(TodosPermissions.ListsRead).AddPermission(TodosPermissions.ListsWrite).AddPermission(TodosPermissions.ItemsNudge);
        builder.Services
            .AddDomainEventHandler<ListCreated, TodosProbe>()
            .AddDomainEventHandler<ItemAdded, TodosProbe>()
            .AddDomainEventHandler<ItemCompleted, TodosProbe>()
            .AddDomainEventHandler<ItemReopened, TodosProbe>();
        builder.Services.AddUseCases(typeof(TodosModule).Assembly);
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints) => endpoints.MapUseCases(typeof(TodosModule).Assembly);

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
