using System.Reflection;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class ModuleConnectionTests
{
    private sealed class ShopDbContext(DbContextOptions<ShopDbContext> options) : DbContext(options);

    private static IConfiguration Settings(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(pair => KeyValuePair.Create(pair.Key, (string?)pair.Value))).Build();

    [Fact]
    public void Without_a_role_of_its_own_a_module_runs_on_the_database_connection()
    {
        var connection = ModuleConnection<ShopDbContext>.From(Settings(("ConnectionStrings:db", "Host=postgres;Database=app")), "db", "shop");

        Assert.False(connection.HasOwnRole);
        Assert.Equal(connection.Deploy, connection.Runtime);
        Assert.Equal("shop", connection.Schema);
    }

    [Fact]
    public void A_module_role_is_read_from_the_connection_named_after_the_schema_and_gets_the_same_limits()
    {
        var connection = ModuleConnection<ShopDbContext>.From(Settings(
            ("ConnectionStrings:db", "Host=postgres;Database=app;Username=deploy;Password=a"),
            ("ConnectionStrings:db-shop", "Host=postgres;Database=app;Username=deploy;Password=a;Username=shop;Password=b;Timeout=30")), "db", "shop");

        Assert.True(connection.HasOwnRole);
        var runtime = new NpgsqlConnectionStringBuilder(connection.Runtime);
        Assert.Equal(("shop", "b"), (runtime.Username, runtime.Password));
        Assert.Equal(PostgresConnectionString.ConnectTimeoutSeconds, runtime.Timeout);
        Assert.Equal("deploy", new NpgsqlConnectionStringBuilder(connection.Deploy).Username);
    }

    [Fact]
    public async Task A_module_role_without_a_user_or_a_password_is_refused_before_PostgreSQL_is_asked()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ModuleRole.GrantAsync("Host=unreachable", "shop", new NpgsqlConnectionStringBuilder("Host=postgres"), TestContext.Current.CancellationToken));

        Assert.Contains("shop", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Notifications_declares_its_relationship_to_Todos()
    {
        var declared = Assert.Single(typeof(NotificationsModule).Assembly.GetCustomAttributes<ContextRelationshipAttribute>());

        Assert.Equal(("Todos", RelationshipPattern.AntiCorruptionLayer), (declared.Upstream, declared.Pattern));
    }
}
