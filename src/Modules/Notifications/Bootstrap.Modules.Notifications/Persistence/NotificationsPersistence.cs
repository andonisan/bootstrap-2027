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
        builder.EnrichSqlServerDbContext<NotificationsDbContext>(settings => settings.DisableHealthChecks = true);
        SqlServerHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    public static Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ModuleConnection<NotificationsDbContext>>().MigrateAsync(options => new NotificationsDbContext(options), SqlServer, cancellationToken);
}
