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
        var connectionString = SqlServerConnectionString.From(builder.Configuration, ConnectionName);
        builder.Services.AddDbContextPool<TodosDbContext>(options => options.UseSqlServer(connectionString, SqlServer));
        // The database has one health check, outside the pool, instead of one per DbContext on pooled connections.
        builder.EnrichSqlServerDbContext<TodosDbContext>(settings => settings.DisableHealthChecks = true);
        SqlServerHealthCheck.AddTo(builder.Services, ConnectionName, connectionString);
    }
}
