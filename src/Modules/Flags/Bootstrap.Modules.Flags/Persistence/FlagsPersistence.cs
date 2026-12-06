using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace Bootstrap.Modules.Flags.Persistence;

internal static class FlagsPersistence
{
    public const string ConnectionName = "bootstrap";

    public static void Postgres(NpgsqlDbContextOptionsBuilder npgsql) =>
        PostgresRetries.Briefly(npgsql.MigrationsHistoryTable("__EFMigrationsHistory", FlagsDbContext.Schema));

    public static void AddFlagsPersistence(this IHostApplicationBuilder builder)
    {
        var connection = ModuleConnection<FlagsDbContext>.From(builder.Configuration, ConnectionName, FlagsDbContext.Schema);
        builder.Services.AddSingleton(connection);
        builder.Services.AddDbContextPool<FlagsDbContext>(options => options.UseNpgsql(connection.Runtime, Postgres));
        builder.EnrichNpgsqlDbContext<FlagsDbContext>(settings =>
        {
            settings.DisableHealthChecks = true;
            settings.DisableRetry = true;
        });
        PostgresHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await services.GetRequiredService<ModuleConnection<FlagsDbContext>>().MigrateAsync(options => new FlagsDbContext(options), Postgres, cancellationToken);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlagsDbContext>();
        await RegisterAsync(db, services.GetRequiredService<FeatureFlagCatalog>(), cancellationToken);
    }

    internal static async Task RegisterAsync(FlagsDbContext db, FeatureFlagCatalog catalog, CancellationToken cancellationToken)
    {
        var settings = await db.Settings.ToDictionaryAsync(setting => setting.Key, cancellationToken);
        foreach (var flag in catalog.Flags.Where(flag => flag.HasStoredState))
        {
            var key = FlagKey.Create(flag.Key).OrThrow();
            var kind = KindOf(flag);
            if (!settings.TryGetValue(key, out var setting))
                db.Settings.Add(FlagSetting.Register(key, kind));
            else if (setting.Kind != kind)
                setting.Reclassify(kind);
        }
        await db.SaveChangesAsync(cancellationToken);
    }

    public static StoredKind KindOf(FeatureFlag flag) => flag.Kind == FlagKind.Ops ? StoredKind.Ops : StoredKind.Permission;
}
