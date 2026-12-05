using System.Reflection;
using Bootstrap.BuildingBlocks.Modules;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.Modules.Notifications;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class ModuleConnectionTests
{
    private sealed class ShopDbContext(DbContextOptions<ShopDbContext> options) : DbContext(options);

    private static IConfiguration Settings(params (string Key, string Value)[] settings) =>
        new ConfigurationBuilder().AddInMemoryCollection(settings.Select(pair => KeyValuePair.Create(pair.Key, (string?)pair.Value))).Build();

    [Fact]
    public void Without_a_login_of_its_own_a_module_runs_on_the_database_connection()
    {
        var connection = ModuleConnection<ShopDbContext>.From(Settings(("ConnectionStrings:db", "Server=sql;Database=app")), "db", "shop");

        Assert.False(connection.HasOwnUser);
        Assert.Equal(connection.Deploy, connection.Runtime);
        Assert.Equal("shop", connection.Schema);
    }

    [Fact]
    public void A_module_login_is_read_from_the_connection_named_after_the_schema_and_gets_the_same_limits()
    {
        var connection = ModuleConnection<ShopDbContext>.From(Settings(
            ("ConnectionStrings:db", "Server=sql;Database=app;User ID=deploy;Password=a"),
            ("ConnectionStrings:db-shop", "Server=sql;Database=app;User ID=shop;Password=b;Connect Timeout=30")), "db", "shop");

        Assert.True(connection.HasOwnUser);
        var runtime = new SqlConnectionStringBuilder(connection.Runtime);
        Assert.Equal("shop", runtime.UserID);
        Assert.Equal(SqlServerConnectionString.ConnectTimeoutSeconds, runtime.ConnectTimeout);
        Assert.Equal("deploy", new SqlConnectionStringBuilder(connection.Deploy).UserID);
    }

    [Fact]
    public async Task A_module_login_without_a_user_or_a_password_is_refused_before_SQL_Server_is_asked()
    {
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            ModuleSqlUser.GrantAsync("Server=unreachable", "shop", new SqlConnectionStringBuilder("Server=sql;Integrated Security=true"), TestContext.Current.CancellationToken));

        Assert.Contains("shop", refused.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Notifications_declares_its_relationship_to_Todos()
    {
        var declared = Assert.Single(typeof(NotificationsModule).Assembly.GetCustomAttributes<ContextRelationshipAttribute>());

        Assert.Equal(("Todos", RelationshipPattern.AntiCorruptionLayer), (declared.Upstream, declared.Pattern));
    }
}
