using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Bootstrap.UnitTests.Messaging;

[Trait("Size", "medium")]
public sealed class EnqueueIntegrationEventsTests(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private MessagingDbContext NewContext() => new(database.Options<MessagingDbContext>());

    public async ValueTask InitializeAsync() => await database.ResetAsync(NewContext());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static IIntegrationEvent? Map(IDomainEvent domainEvent) =>
        domainEvent is Pinged { Text: not "private" } pinged ? new Ping(Guid.NewGuid(), Now, pinged.Text) : null;

    [Fact]
    public async Task The_mapped_domain_events_land_in_the_outbox_and_the_entity_forgets_them()
    {
        await using var db = NewContext();
        var pinger = new Pinger();
        db.Pingers.Add(pinger);
        pinger.Ping("one");
        pinger.Ping("private");
        pinger.Ping("two");

        db.EnqueueIntegrationEvents(Map);
        await db.SaveChangesAsync(Ct);

        var texts = await db.Set<OutboxMessage>().Select(message => message.Payload).ToListAsync(Ct);
        Assert.Equal(2, texts.Count);
        Assert.Contains(texts, payload => payload.Contains("\"one\"", StringComparison.Ordinal));
        Assert.Contains(texts, payload => payload.Contains("\"two\"", StringComparison.Ordinal));
        Assert.Empty(pinger.DomainEvents);
    }

    [Fact]
    public async Task An_entity_added_by_reference_is_found_too()
    {
        await using var db = NewContext();
        var pinger = new Pinger();
        db.Pingers.Add(pinger);
        await db.SaveChangesAsync(Ct);
        pinger.Ping("later");

        db.EnqueueIntegrationEvents(Map);
        await db.SaveChangesAsync(Ct);

        Assert.Single(await db.Set<OutboxMessage>().ToListAsync(Ct));
    }
}
