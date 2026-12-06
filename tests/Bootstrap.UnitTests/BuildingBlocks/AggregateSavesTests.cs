using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.UnitTests.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class AggregateSavesTests(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly Error Changed = new Error.Conflict("pinger.changed", "Changed.");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MessagingDbContext Context(params IInterceptor[] interceptors) => new(database.Options<MessagingDbContext>(interceptors));

    public async ValueTask InitializeAsync() => await database.ResetAsync(Context());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_save_that_goes_through_gives_the_value_back()
    {
        await using var db = Context();
        var pinger = new Pinger();
        db.Pingers.Add(pinger);

        var saved = await db.SaveAsync(pinger, Changed, Ct);

        Assert.Same(pinger, saved.OrThrow());
        Assert.Equal(1, await db.Pingers.CountAsync(Ct));
    }

    [Fact]
    public async Task A_save_that_another_request_beat_is_the_conflict_and_forgets_what_it_tracked()
    {
        await using var db = Context(new ConcurrentWriter());
        db.Pingers.Add(new Pinger());

        var saved = await db.SaveAsync("unused", Changed, Ct);

        Assert.True(saved is Error error && error == Changed);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    /// <summary>Fails every save the way SQL Server does when the rowversion moved on.</summary>
    private sealed class ConcurrentWriter : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default) =>
            throw new DbUpdateConcurrencyException("The row changed.");
    }
}
