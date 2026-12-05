using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Modules.Notifications.Persistence;

internal static class NotificationsPersistence
{
    public const string ConnectionName = "bootstrap";

    public static void SqlServer(SqlServerDbContextOptionsBuilder sql) =>
        sql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema);

    public static void AddNotificationsPersistence(this IHostApplicationBuilder builder)
    {
        var connection = ModuleConnection<NotificationsDbContext>.From(builder.Configuration, ConnectionName, NotificationsDbContext.Schema);
        builder.Services.AddSingleton(connection);
        builder.Services.AddDbContextPool<NotificationsDbContext>(options => options.UseSqlServer(connection.Runtime, SqlServer));
        // The database has one health check, outside the pool, instead of one per DbContext on pooled connections.
        builder.EnrichSqlServerDbContext<NotificationsDbContext>(settings => settings.DisableHealthChecks = true);
        SqlServerHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    /// <summary>Migrates with the database's connection, then gives the module's own login, if it has one, its schema.</summary>
    public static Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ModuleConnection<NotificationsDbContext>>().MigrateAsync(options => new NotificationsDbContext(options), SqlServer, cancellationToken);
}
