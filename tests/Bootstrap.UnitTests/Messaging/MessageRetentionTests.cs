using System.Globalization;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bootstrap.UnitTests.Messaging;

[Trait("Size", "medium")]
public sealed class MessageRetentionTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Cutoff = Now.AddDays(-7);

    private readonly Clock _clock = new(Now);
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ServiceProvider _services;

    private readonly TestDatabase _database;

    public MessageRetentionTests(TestDatabase database)
    {
        _database = database;
        _services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(_logs).AddFilter("Microsoft", LogLevel.None))
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("MessageRetention:BatchSize", "1")]).Build())
            .AddSingleton<TimeProvider>(_clock)
            .AddDbContext<MessagingDbContext>(options => options.UseNpgsql(_database.ConnectionString))
            .AddMessageRetention<MessagingDbContext>()
            .BuildServiceProvider();
    }

    public async ValueTask InitializeAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await _database.ResetAsync(scope.ServiceProvider.GetRequiredService<MessagingDbContext>());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private MessageRetention<MessagingDbContext> Retention =>
        _services.GetServices<IHostedService>().OfType<MessageRetention<MessagingDbContext>>().Single();

    private static OutboxMessage Outbox(string text) => OutboxMessage.From(new Ping(Guid.NewGuid(), Cutoff.AddDays(-1), text));

    private async Task StoreAsync(IEnumerable<OutboxMessage> outbox, IEnumerable<InboxMessage> inbox)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        db.Set<OutboxMessage>().AddRange(outbox);
        db.Set<InboxMessage>().AddRange(inbox);
        await db.SaveChangesAsync(Ct);
    }

    private async Task<(string[] Outbox, string[] Inbox)> RemainingAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        var outbox = await db.Set<OutboxMessage>().Select(message => message.Payload).ToListAsync(Ct);
        var inbox = await db.Set<InboxMessage>().Select(message => message.Handler).ToListAsync(Ct);
        return ([.. outbox.Select(payload => JsonSerializer.Deserialize<Ping>(payload, JsonSerializerOptions.Web)!.Text).Order(StringComparer.Ordinal)],
            [.. inbox.Order(StringComparer.Ordinal)]);
    }

    [Fact]
    public async Task Processed_rows_older_than_the_retention_are_deleted_and_the_rest_stay()
    {
        var old = Outbox("old");
        old.MarkProcessed(Cutoff.AddTicks(-1));
        var older = Outbox("older");
        older.MarkProcessed(Cutoff.AddDays(-1));
        var atTheCutoff = Outbox("at the cutoff");
        atTheCutoff.MarkProcessed(Cutoff);
        var pending = Outbox("pending");
        var givenUp = Outbox("given up");
        givenUp.MarkPoisoned(new PoisonMessageException("unreadable"), Cutoff.AddDays(-1));
        await StoreAsync(
            [old, older, atTheCutoff, pending, givenUp],
            [new(Guid.NewGuid(), "old", Cutoff.AddTicks(-1)), new(Guid.NewGuid(), "at the cutoff", Cutoff), new(Guid.NewGuid(), "new", Now)]);

        Assert.Equal(3, await Retention.PurgeOnceAsync(Ct));

        var (outbox, inbox) = await RemainingAsync();
        Assert.Equal(["at the cutoff", "given up", "pending"], outbox);
        Assert.Equal(["at the cutoff", "new"], inbox);
        var purged = Assert.Single(_logs.Entries);
        Assert.Equal(LogLevel.Information, purged.Level);
        Assert.Equal(string.Create(CultureInfo.InvariantCulture, $"Deleted 3 processed MessagingDbContext messages from before {Cutoff}"), purged.Message);
    }

    [Fact]
    public async Task Nothing_to_delete_logs_nothing()
    {
        await StoreAsync([Outbox("pending")], []);

        Assert.Equal(0, await Retention.PurgeOnceAsync(Ct));

        Assert.Empty(_logs.Entries);
    }

    [Fact]
    public async Task The_worker_survives_a_failed_purge()
    {
        await using var broken = new ServiceCollection().BuildServiceProvider();
        var retention = ActivatorUtilities.CreateInstance<MessageRetention<MessagingDbContext>>(_services, broken.GetRequiredService<IServiceScopeFactory>());

        Assert.Equal(0, await retention.PurgeOnceAsync(Ct));

        var failed = Assert.Single(_logs.Entries);
        Assert.Equal(LogLevel.Error, failed.Level);
        Assert.Equal("Deleting the old MessagingDbContext messages failed; the next purge retries", failed.Message);
        Assert.IsType<InvalidOperationException>(failed.Exception);
    }

    [Fact]
    public async Task A_failed_purge_while_stopping_stops_the_worker()
    {
        await using var broken = new ServiceCollection().BuildServiceProvider();
        var retention = ActivatorUtilities.CreateInstance<MessageRetention<MessagingDbContext>>(_services, broken.GetRequiredService<IServiceScopeFactory>());

        var stopped = await Assert.ThrowsAsync<OperationCanceledException>(() => retention.PurgeOnceAsync(new CancellationToken(canceled: true)));
        Assert.IsType<InvalidOperationException>(stopped.InnerException);
        Assert.True(stopped.CancellationToken.IsCancellationRequested);
        Assert.Equal("The retention worker stopped during a purge.", stopped.Message);
        Assert.Empty(_logs.Entries);
    }

    [Fact]
    public async Task A_cancellation_while_stopping_goes_through_as_it_is()
    {
        var cancelled = new OperationCanceledException("cancelled");
        var retention = ActivatorUtilities.CreateInstance<MessageRetention<MessagingDbContext>>(_services, new ThrowingScopes(cancelled));

        Assert.Same(cancelled, await Assert.ThrowsAsync<OperationCanceledException>(() => retention.PurgeOnceAsync(new CancellationToken(canceled: true))));
    }

    [Fact]
    public async Task The_worker_purges_at_start_then_waits_the_interval()
    {
        var old = Outbox("old");
        old.MarkProcessed(Cutoff.AddDays(-1));
        await StoreAsync([old], []);

        await Retention.StartAsync(Ct);
        var pause = await _clock.Sleeping.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System, Ct);
        await Retention.StopAsync(Ct);

        Assert.Equal(TimeSpan.FromHours(1), pause);
        Assert.Empty((await RemainingAsync()).Outbox);
    }

    [Fact]
    public async Task The_options_come_from_the_MessageRetention_section_and_the_worker_is_added_once()
    {
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("MessageRetention:Retention", "2.00:00:00")]).Build())
            .AddDbContext<MessagingDbContext>(options => options.UseNpgsql(_database.ConnectionString))
            .AddOutbox<MessagingDbContext>()
            .AddMessageRetention<MessagingDbContext>()
            .BuildServiceProvider();

        var options = services.GetRequiredService<Microsoft.Extensions.Options.IOptions<MessageRetentionOptions>>().Value;
        Assert.Equal(TimeSpan.FromDays(2), options.Retention);
        Assert.Equal(TimeSpan.FromHours(1), options.PurgeInterval);
        Assert.Equal(500, options.BatchSize);
        Assert.Single(services.GetServices<IHostedService>().OfType<MessageRetention<MessagingDbContext>>());
        Assert.Same(TimeProvider.System, services.GetRequiredService<TimeProvider>());
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
