using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Bootstrap.Modules.Todos.Persistence;

internal static class TodosPersistence
{
    public const string ConnectionName = "bootstrap";

    public static void Postgres(NpgsqlDbContextOptionsBuilder npgsql) =>
        PostgresRetries.Briefly(npgsql.MigrationsHistoryTable("__EFMigrationsHistory", TodosDbContext.Schema));

    public static void AddTodosPersistence(this IHostApplicationBuilder builder)
    {
        var connection = ModuleConnection<TodosDbContext>.From(builder.Configuration, ConnectionName, TodosDbContext.Schema);
        builder.Services.AddSingleton(connection);
        builder.Services.AddDbContextPool<TodosDbContext>(options => options.UseNpgsql(connection.Runtime, Postgres));
        builder.EnrichNpgsqlDbContext<TodosDbContext>(settings =>
        {
            settings.DisableHealthChecks = true;
            settings.DisableRetry = true;
        });
        PostgresHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    public static Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ModuleConnection<TodosDbContext>>().MigrateAsync(options => new TodosDbContext(options), Postgres, cancellationToken);
}
