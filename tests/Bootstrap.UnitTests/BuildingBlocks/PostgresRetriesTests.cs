using Bootstrap.BuildingBlocks.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class PostgresRetriesTests
{
    [Fact]
    public void A_transient_failure_is_tried_three_times_in_all_and_then_given_up()
    {
        var options = new DbContextOptionsBuilder<DbContext>()
            .UseNpgsql("Host=db", npgsql => PostgresRetries.Briefly(npgsql))
            .Options;
        using var context = new DbContext(options);
        var attempts = 0;

        var error = Assert.Throws<RetryLimitExceededException>(() => context.Database.CreateExecutionStrategy().Execute(() =>
        {
            attempts++;
            throw new NpgsqlException("The server did not answer.", new TimeoutException());
        }));

        Assert.Equal(PostgresRetries.MaxRetryCount + 1, attempts);
        Assert.IsType<NpgsqlException>(error.InnerException);
    }

    [Fact]
    public void A_failure_that_is_not_transient_is_not_tried_again()
    {
        var options = new DbContextOptionsBuilder<DbContext>()
            .UseNpgsql("Host=db", npgsql => PostgresRetries.Briefly(npgsql))
            .Options;
        using var context = new DbContext(options);
        var attempts = 0;

        Assert.Throws<InvalidOperationException>(() => context.Database.CreateExecutionStrategy().Execute(() =>
        {
            attempts++;
            throw new InvalidOperationException("A bug.");
        }));

        Assert.Equal(1, attempts);
    }
}
