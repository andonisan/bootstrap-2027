using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Flags.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.Modules.Flags.Persistence;

internal static class FlagsPersistence
{
    public const string ConnectionName = "bootstrap";

    public static void SqlServer(SqlServerDbContextOptionsBuilder sql) =>
        sql.MigrationsHistoryTable("__EFMigrationsHistory", FlagsDbContext.Schema);

    public static void AddFlagsPersistence(this IHostApplicationBuilder builder)
    {
        var connection = ModuleConnection<FlagsDbContext>.From(builder.Configuration, ConnectionName, FlagsDbContext.Schema);
        builder.Services.AddSingleton(connection);
        builder.Services.AddDbContextPool<FlagsDbContext>(options => options.UseSqlServer(connection.Runtime, SqlServer));
        // The database has one health check, outside the pool, instead of one per DbContext on pooled connections.
        builder.EnrichSqlServerDbContext<FlagsDbContext>(settings => settings.DisableHealthChecks = true);
        SqlServerHealthCheck.AddTo(builder.Services, ConnectionName, connection.Deploy);
    }

    /// <summary>
    /// Migrates with the database's connection, gives the module's own login, if it has one, its schema, and then gives
    /// every ops and permission flag of the catalog a setting, off, so each one has a version to be changed against.
    /// </summary>
    public static async Task MigrateAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        await services.GetRequiredService<ModuleConnection<FlagsDbContext>>().MigrateAsync(options => new FlagsDbContext(options), SqlServer, cancellationToken);
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FlagsDbContext>();
        await RegisterAsync(db, services.GetRequiredService<FeatureFlagCatalog>(), cancellationToken);
    }

    /// <summary>Adds a setting for each stored flag of the catalog that has none, and moves one whose kind changed. A setting the catalog no longer has is left alone: it is never on.</summary>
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
