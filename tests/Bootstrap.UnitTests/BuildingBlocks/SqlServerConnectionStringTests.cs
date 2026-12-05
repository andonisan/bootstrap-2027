using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class SqlServerConnectionStringTests
{
    [Theory]
    [InlineData("Server=db", 5)]
    [InlineData("Server=db;Connect Timeout=30", 5)]
    [InlineData("Server=db;Connect Timeout=2", 2)]
    public void The_connect_timeout_is_never_longer_than_five_seconds(string configured, int expected)
    {
        var limited = new SqlConnectionStringBuilder(SqlServerConnectionString.Limit(configured));

        Assert.Equal(expected, limited.ConnectTimeout);
        Assert.Equal("db", limited.DataSource);
    }

    [Fact]
    public void The_pool_never_blocks_after_a_failed_open()
    {
        var limited = new SqlConnectionStringBuilder(SqlServerConnectionString.Limit("Server=db;PoolBlockingPeriod=AlwaysBlock"));

        Assert.Equal(PoolBlockingPeriod.NeverBlock, limited.PoolBlockingPeriod);
    }

    [Fact]
    public void A_configured_connection_string_is_limited()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:bootstrap", "Server=db;Initial Catalog=app")])
            .Build();

        var read = SqlServerConnectionString.From(configuration, "bootstrap");

        Assert.Equal(SqlServerConnectionString.Limit("Server=db;Initial Catalog=app"), read);
        Assert.Equal("app", new SqlConnectionStringBuilder(read).InitialCatalog);
    }

    [Fact]
    public void A_missing_connection_string_says_who_sets_it()
    {
        var configuration = new ConfigurationBuilder().Build();

        var error = Assert.Throws<InvalidOperationException>(() => SqlServerConnectionString.From(configuration, "bootstrap"));

        Assert.Equal("ConnectionStrings:bootstrap is not set; aspire start sets it.", error.Message);
    }
}
