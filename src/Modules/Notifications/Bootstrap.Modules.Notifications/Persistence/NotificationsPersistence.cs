using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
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
        var connectionString = builder.Configuration.GetConnectionString(ConnectionName)
            ?? throw new InvalidOperationException($"ConnectionStrings:{ConnectionName} is not set; aspire start sets it.");
        builder.Services.AddDbContextPool<NotificationsDbContext>(options => options.UseSqlServer(connectionString, SqlServer));
        builder.EnrichSqlServerDbContext<NotificationsDbContext>();
    }
}
