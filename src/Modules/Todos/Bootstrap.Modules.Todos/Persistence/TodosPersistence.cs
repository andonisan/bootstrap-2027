using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Modules.Todos.Persistence;

internal static class TodosPersistence
{
    public const string ConnectionName = "bootstrap";

    // Opening a connection is not cancellable once the pool starts the login, so it is short: a request can end near its timeout.
    public const int ConnectTimeoutSeconds = 5;

    public static void SqlServer(SqlServerDbContextOptionsBuilder sql) =>
        sql.MigrationsHistoryTable("__EFMigrationsHistory", TodosDbContext.Schema);

    public static void AddTodosPersistence(this IHostApplicationBuilder builder)
    {
        var configured = new SqlConnectionStringBuilder(builder.Configuration.GetConnectionString(ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionName} is not set; aspire start sets it."));
        configured.ConnectTimeout = Math.Min(configured.ConnectTimeout, ConnectTimeoutSeconds);
        var connectionString = configured.ConnectionString;
        builder.Services.AddDbContextPool<TodosDbContext>(options => options.UseSqlServer(connectionString, SqlServer));
        builder.EnrichSqlServerDbContext<TodosDbContext>();
    }
}
