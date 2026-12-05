using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Modules.Todos.Persistence;

internal static class TodosPersistence
{
    public const string ConnectionName = "bootstrap";

    public static void SqlServer(SqlServerDbContextOptionsBuilder sql) =>
        sql.MigrationsHistoryTable("__EFMigrationsHistory", TodosDbContext.Schema);

    public static void AddTodosPersistence(this IHostApplicationBuilder builder)
    {
        var connection = ModuleConnection<TodosDbContext>.From(builder.Configuration, ConnectionName, TodosDbContext.Schema);
        builder.Services.AddSingleton(connection);
        builder.Services.AddDbContextPool<TodosDbContext>(options => options.UseSqlServer(connection.Runtime, SqlServer));
        // The database has one health check, outside the pool, instead of one per DbContext on pooled connections.
        builder.EnrichSqlServerDbContext<TodosDbContext>(settings => settings.DisableHealthChecks = true);
        SqlServerHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    /// <summary>Migrates with the database's connection, then gives the module's own login, if it has one, its schema.</summary>
    public static Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ModuleConnection<TodosDbContext>>().MigrateAsync(options => new TodosDbContext(options), SqlServer, cancellationToken);
}
