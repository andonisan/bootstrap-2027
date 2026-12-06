using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Bootstrap.Modules.Notifications.Persistence;

internal static class NotificationsPersistence
{
    public const string ConnectionName = "bootstrap";

    public static void Postgres(NpgsqlDbContextOptionsBuilder npgsql) =>
        PostgresRetries.Briefly(npgsql.MigrationsHistoryTable("__EFMigrationsHistory", NotificationsDbContext.Schema));

    public static void AddNotificationsPersistence(this IHostApplicationBuilder builder)
    {
        var connection = ModuleConnection<NotificationsDbContext>.From(builder.Configuration, ConnectionName, NotificationsDbContext.Schema);
        builder.Services.AddSingleton(connection);
        builder.Services.AddDbContextPool<NotificationsDbContext>(options => options.UseNpgsql(connection.Runtime, Postgres));
        builder.EnrichNpgsqlDbContext<NotificationsDbContext>(settings =>
        {
            settings.DisableHealthChecks = true;
            settings.DisableRetry = true;
        });
        PostgresHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    public static Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken) =>
        services.GetRequiredService<ModuleConnection<NotificationsDbContext>>().MigrateAsync(options => new NotificationsDbContext(options), Postgres, cancellationToken);
}
