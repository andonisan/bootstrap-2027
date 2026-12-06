using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class PostgresConnectionStringTests
{
    [Theory]
    [InlineData("Host=db", 5)]
    [InlineData("Host=db;Timeout=30", 5)]
    [InlineData("Host=db;Timeout=0", 5)]
    [InlineData("Host=db;Timeout=2", 2)]
    public void The_connect_timeout_is_never_longer_than_five_seconds_nor_endless(string configured, int expected)
    {
        var limited = new NpgsqlConnectionStringBuilder(PostgresConnectionString.Limit(configured));

        Assert.Equal(expected, limited.Timeout);
        Assert.Equal("db", limited.Host);
    }

    [Theory]
    [InlineData("Host=db", 10)]
    [InlineData("Host=db;Command Timeout=30", 10)]
    [InlineData("Host=db;Command Timeout=0", 10)]
    [InlineData("Host=db;Command Timeout=4", 4)]
    public void A_command_is_never_given_more_than_ten_seconds_nor_endless(string configured, int expected)
    {
        var limited = new NpgsqlConnectionStringBuilder(PostgresConnectionString.Limit(configured));

        Assert.Equal(expected, limited.CommandTimeout);
    }

    [Fact]
    public void A_configured_connection_string_is_limited()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection([new("ConnectionStrings:bootstrap", "Host=db;Database=app")])
            .Build();

        var read = PostgresConnectionString.From(configuration, "bootstrap");

        Assert.Equal(PostgresConnectionString.Limit("Host=db;Database=app"), read);
        Assert.Equal("app", new NpgsqlConnectionStringBuilder(read).Database);
    }

    [Fact]
    public void A_missing_connection_string_says_who_sets_it()
    {
        var configuration = new ConfigurationBuilder().Build();

        var error = Assert.Throws<InvalidOperationException>(() => PostgresConnectionString.From(configuration, "bootstrap"));

        Assert.Equal("ConnectionStrings:bootstrap is not set; aspire start sets it.", error.Message);
    }
}
