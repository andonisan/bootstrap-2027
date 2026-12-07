using System.Text.Json;
using Bootstrap.BuildingBlocks.Features;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Flags;
using Bootstrap.Modules.Flags.Domain;
using Bootstrap.Modules.Flags.Features.Flags;
using Bootstrap.Modules.Flags.Persistence;
using Bootstrap.Modules.Flags.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Bootstrap.UnitTests.Todos.A;

namespace Bootstrap.UnitTests.Flags;

[Trait("Size", "medium")]
public sealed class FlagsPersistenceTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly FeatureFlag Live = new("live", "An ops toggle.", "Todos", null, FlagKind.Ops);
    private static readonly FeatureFlag Beta = new("beta", "A permission toggle.", "Todos", null, FlagKind.Permission);
    private static readonly FeatureFlag Release = new("release", "A release toggle.", "Todos", new DateOnly(2027, 1, 1));

    private readonly TestDatabase _database;

    public FlagsPersistenceTests(TestDatabase database) => _database = database;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private FlagsDbContext NewContext() => new(_database.Options<FlagsDbContext>());

    public async ValueTask InitializeAsync() => await _database.ResetAsync(NewContext());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static FlagKey Key(FeatureFlag flag) => FlagKey.Create(flag.Key).OrThrow();

    private static ChangedBy By => ChangedBy.Create("user-1").OrThrow();

    private static ChangedAt At => ChangedAt.Now(new Microsoft.Extensions.Time.Testing.FakeTimeProvider(Now));

    private static Bootstrap.Modules.Flags.Domain.Audience Admins =>
        new(RoleList.Create(["admin"], Bootstrap.BuildingBlocks.Authorization.Roles.All).OrThrow(), UserList.None, Rollout.None);

    private async Task<FlagSetting> SettingAsync(FeatureFlag flag)
    {
        await using var db = NewContext();
        return await db.Settings.AsNoTracking().SingleAsync(setting => setting.Key == Key(flag), Ct);
    }

    [Fact]
    public void The_design_time_context_uses_sql_server_the_module_schema_and_a_model_the_migrations_cover()
    {
        using var db = new FlagsDbContextFactory().CreateDbContext([]);

        Assert.True(db.Database.IsNpgsql());
        Assert.Equal(FlagsDbContext.Schema, db.Model.GetDefaultSchema());
        Assert.False(db.Database.HasPendingModelChanges(), "The Flags model has changes no migration covers: run dotnet ef migrations add.");
        Assert.Equal("Flags", new FlagsModule().Name);
    }

    [Fact]
    public async Task Each_ops_and_permission_flag_gets_a_setting_that_starts_off_and_a_release_flag_gets_none()
    {
        await using (var db = NewContext())
            await FlagsPersistence.RegisterAsync(db, new FeatureFlagCatalog([Live, Beta, Release]), Ct);
        await using (var again = NewContext())
            await FlagsPersistence.RegisterAsync(again, new FeatureFlagCatalog([Live, Beta, Release]), Ct);

        await using var read = NewContext();
        var settings = await read.Settings.AsNoTracking().OrderBy(setting => setting.Key).ToListAsync(Ct);
        Assert.Equal([("beta", StoredKind.Permission, FlagState.Off), ("live", StoredKind.Ops, FlagState.Off)],
            settings.Select(setting => (setting.Key.Value, setting.Kind, setting.State)));
    }

    [Fact]
    public async Task A_permission_flag_the_catalog_moves_to_ops_stops_being_selected()
    {
        await using (var db = NewContext())
            await FlagsPersistence.RegisterAsync(db, new FeatureFlagCatalog([Beta]), Ct);
        await using (var db = NewContext())
        {
            var setting = await db.Settings.SingleAsync(Ct);
            setting.Change(FlagChoice.Create(FlagState.Selected, Admins).OrThrow(), By, At).OrThrow();
            Assert.Equal(2, await db.SaveChangesAsync(Ct));
        }

        await using (var db = NewContext())
            await FlagsPersistence.RegisterAsync(db, new FeatureFlagCatalog([Beta with { Kind = FlagKind.Ops }]), Ct);

        var moved = await SettingAsync(Beta);
        Assert.Equal((StoredKind.Ops, FlagState.Off), (moved.Kind, moved.State));
    }

    [Fact]
    public void A_change_saved_writes_its_audit_row_in_the_same_save_even_a_synchronous_one()
    {
        using (var db = NewContext())
        {
            var setting = FlagSetting.Register(Key(Beta), StoredKind.Permission);
            setting.Change(FlagChoice.Create(FlagState.On, Admins).OrThrow(), By, At).OrThrow();
            db.Settings.Add(setting);
            db.SaveChanges();
        }

        using var read = NewContext();
        var change = read.Changes.AsNoTracking().Single();
        Assert.Equal((Key(Beta), By, At), (change.Key, change.By, change.At));
        Assert.Equal("Off", JsonDocument.Parse(change.From.Value).RootElement.GetProperty("state").GetString());
        Assert.Equal("On", JsonDocument.Parse(change.To.Value).RootElement.GetProperty("state").GetString());
        Assert.Equal(7, change.Id.Value.Version);
    }

    [Fact]
    public async Task A_change_to_a_flag_with_no_setting_is_not_found_and_one_from_another_version_is_a_conflict()
    {
        await using (var db = NewContext())
            await FlagsPersistence.RegisterAsync(db, new FeatureFlagCatalog([Beta]), Ct);

        await using var context = NewContext();
        var missing = await context.ChangeAsync(Key(Live), 0, setting => setting, Ct);
        var stale = await context.ChangeAsync(Key(Beta), 1, setting => setting, Ct);

        Assert.Equal(FlagsErrors.Codes.NotFound, ErrorOf(missing).Code);
        Assert.IsType<Error.Conflict>(ErrorOf(stale));
    }

    private ServiceProvider Services(FeatureFlagCatalog catalog, string connectionString, params (string Key, string Value)[] settings)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(settings.Select(setting => KeyValuePair.Create(setting.Key, (string?)setting.Value)))
            .Build();
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton(catalog);
        services.AddDbContext<FlagsDbContext>(options => options.UseNpgsql(connectionString));
        services.AddHybridCache();
        services.AddSingleton<FlagStates>();
        services.AddSingleton<StoredFlagDefinitions>();
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task The_definitions_come_from_the_settings_for_stored_flags_and_from_configuration_for_the_rest()
    {
        var tooLong = new FeatureFlag("a" + new string('b', FlagKey.MaxLength), "A long key.", "Todos", null, FlagKind.Ops);
        var catalog = new FeatureFlagCatalog([Live, Beta, Release, tooLong]);
        await using (var db = NewContext())
            await FlagsPersistence.RegisterAsync(db, new FeatureFlagCatalog([Live, Beta]), Ct);
        await using (var db = NewContext())
        {
            var live = await db.Settings.SingleAsync(setting => setting.Key == Key(Live), Ct);
            live.Change(FlagChoice.Create(FlagState.On, Admins).OrThrow(), By, At).OrThrow();
            await db.SaveChangesAsync(Ct);
        }
        await using var services = Services(catalog, _database.ConnectionString, ("FeatureManagement:release", "true"));
        var definitions = services.GetRequiredService<StoredFlagDefinitions>();

        var all = new List<string>();
        await foreach (var definition in definitions.GetAllFeatureDefinitionsAsync().WithCancellation(Ct))
            all.Add($"{definition.Name}:{string.Join('+', definition.EnabledFor.Select(filter => filter.Name))}");

        Assert.Equal(["beta:", "live:AlwaysOn", "release:AlwaysOn"], all.Order(StringComparer.Ordinal));
        Assert.Null(await definitions.GetFeatureDefinitionAsync("not-in-the-catalog"));
        Assert.Null(await definitions.GetFeatureDefinitionAsync(tooLong.Key));
    }

    [Fact]
    public async Task A_setting_that_cannot_be_read_is_an_error_the_gate_turns_off()
    {
        var unreachable = new NpgsqlConnectionStringBuilder(_database.ConnectionString) { Database = $"missing_{Guid.NewGuid():N}", Timeout = 5 }.ConnectionString;
        await using var services = Services(new FeatureFlagCatalog([Live]), unreachable);

        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => services.GetRequiredService<StoredFlagDefinitions>().GetFeatureDefinitionAsync("live"));

        Assert.Equal("The setting of the flag 'live' could not be read.", refused.Message);
        Assert.IsAssignableFrom<System.Data.Common.DbException>(refused.InnerException);
    }

    [Fact]
    public async Task A_view_of_a_flag_has_its_setting_and_its_version()
    {
        await using (var db = NewContext())
            await FlagsPersistence.RegisterAsync(db, new FeatureFlagCatalog([Beta]), Ct);

        await using var context = NewContext();
        var settings = await context.ReadAllAsync(Ct);

        var (setting, version) = settings["beta"];
        Assert.Equal(FlagState.Off, setting.State);
        Assert.NotEqual(0u, version);
    }
}
