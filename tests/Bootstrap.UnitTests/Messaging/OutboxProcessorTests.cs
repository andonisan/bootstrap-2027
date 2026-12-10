using System.Globalization;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bootstrap.UnitTests.Messaging;

[Trait("Size", "medium")]
public sealed class OutboxProcessorTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Clock _clock = new(Now);
    private readonly PingHandler _handler = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ServiceProvider _services;

    private readonly TestDatabase _database;

    public OutboxProcessorTests(TestDatabase database)
    {
        _database = database;
        _services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(_logs).AddFilter("Microsoft", LogLevel.None))
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("Outbox:PollInterval", "00:00:00.010")]).Build())
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton(_handler)
            .AddDbContext<MessagingDbContext>(options => options.UseNpgsql(_database.ConnectionString))
            .AddOutbox<MessagingDbContext>()
            .Configure<OutboxOptions>(options =>
            {
                options.BatchSize = 2;
                options.MaxAttempts = 2;
            })
            .AddIntegrationEventHandler<Ping, PingHandler>()
            .BuildServiceProvider();
    }

    public async ValueTask InitializeAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await _database.ResetAsync(scope.ServiceProvider.GetRequiredService<MessagingDbContext>());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Ping> EnqueueAsync(string text, DateTimeOffset? at = null, string? key = null)
    {
        var ping = new Ping(Guid.NewGuid(), at ?? Now, text, key);
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        db.Set<OutboxMessage>().Add(OutboxMessage.From(ping));
        await db.SaveChangesAsync(Ct);
        return ping;
    }

    private async Task<int> ProcessAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor<MessagingDbContext>>().ProcessBatchAsync(Ct);
    }

    private async Task<OutboxMessage> StoredAsync(Guid id)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MessagingDbContext>().Set<OutboxMessage>().SingleAsync(message => message.Id == id, Ct);
    }

    [Fact]
    public async Task A_due_message_is_published_to_its_handler_once_and_marked_processed()
    {
        var ping = await EnqueueAsync("hello");

        Assert.Equal(1, await ProcessAsync());
        Assert.Equal(0, await ProcessAsync());

        Assert.Equal([ping], _handler.Handled);
        var stored = await StoredAsync(ping.Id);
        Assert.Equal(Now, stored.ProcessedAt);
        Assert.Equal(1, stored.Attempts);
    }

    [Fact]
    public async Task Messages_go_out_oldest_first_one_batch_at_a_time()
    {
        var third = await EnqueueAsync("third", Now.AddSeconds(-1));
        var first = await EnqueueAsync("first", Now.AddSeconds(-3));
        var second = await EnqueueAsync("second", Now.AddSeconds(-2));

        Assert.Equal(2, await ProcessAsync());
        Assert.Equal([first, second], _handler.Handled);
        Assert.Equal(1, await ProcessAsync());
        Assert.Equal([first, second, third], _handler.Handled);
    }

    [Fact]
    public async Task A_message_from_the_future_waits()
    {
        await EnqueueAsync("later", Now.AddMinutes(1));

        Assert.Equal(0, await ProcessAsync());
        _clock.SetUtcNow(Now.AddMinutes(1));
        Assert.Equal(1, await ProcessAsync());
    }

    [Fact]
    public async Task A_failed_attempt_is_recorded_and_retried_after_the_backoff()
    {
        _handler.Failures = 1;
        var ping = await EnqueueAsync("hello");

        Assert.Equal(1, await ProcessAsync());
        var failed = await StoredAsync(ping.Id);
        Assert.Equal(1, failed.Attempts);
        Assert.Equal("InvalidOperationException: The mail server is down.", failed.LastError);
        Assert.Equal(Now.AddSeconds(2), failed.NextAttemptAt);
        var retry = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Warning);
        Assert.Equal(string.Create(CultureInfo.InvariantCulture, $"Outbox message {typeof(Ping).FullName} {ping.Id} failed on attempt 1; next attempt at {Now.AddSeconds(2)}"), retry.Message);
        Assert.IsType<InvalidOperationException>(retry.Exception);

        Assert.Equal(0, await ProcessAsync());
        _clock.SetUtcNow(Now.AddSeconds(2));
        Assert.Equal(1, await ProcessAsync());

        Assert.Equal([ping], _handler.Handled);
        Assert.Equal(Now.AddSeconds(2), (await StoredAsync(ping.Id)).ProcessedAt);
    }

    [Fact]
    public async Task A_message_that_keeps_failing_is_given_up_and_not_picked_again()
    {
        _handler.Failures = 10;
        var ping = await EnqueueAsync("hello");

        await ProcessAsync();
        _clock.SetUtcNow(Now.AddMinutes(10));
        await ProcessAsync();
        _clock.SetUtcNow(Now.AddMinutes(20));

        Assert.Equal(0, await ProcessAsync());
        var given = await StoredAsync(ping.Id);
        Assert.Equal(Now.AddMinutes(10), given.FailedAt);
        Assert.Null(given.ProcessedAt);
        Assert.Empty(_handler.Handled);
        var gaveUp = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal($"Outbox message {typeof(Ping).FullName} {ping.Id} failed 2 times and is given up", gaveUp.Message);
        Assert.NotNull(gaveUp.Exception);
    }

    [Fact]
    public async Task A_poison_message_is_given_up_at_once_and_the_messages_behind_it_go_out()
    {
        var poison = await EnqueueAsync("poison", Now.AddSeconds(-1));
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
            var stored = await db.Set<OutboxMessage>().SingleAsync(message => message.Id == poison.Id, Ct);
            db.Entry(stored).Property(message => message.Payload).CurrentValue = """{"id":"not a guid"}""";
            await db.SaveChangesAsync(Ct);
        }
        var good = await EnqueueAsync("good");

        Assert.Equal(2, await ProcessAsync());
        _clock.SetUtcNow(Now.AddHours(1));
        Assert.Equal(0, await ProcessAsync());

        Assert.Equal([good], _handler.Handled);
        var given = await StoredAsync(poison.Id);
        Assert.Equal(Now, given.FailedAt);
        Assert.Equal(1, given.Attempts);
        Assert.StartsWith("PoisonMessageException: The payload of Ping cannot be read", given.LastError, StringComparison.Ordinal);
        Assert.DoesNotContain(_logs.Entries, entry => entry.Level == LogLevel.Warning);
        var gaveUp = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal($"Outbox message {typeof(Ping).FullName} {poison.Id} cannot be read and is given up without a retry", gaveUp.Message);
        Assert.IsType<PoisonMessageException>(gaveUp.Exception);
    }

    [Fact]
    public async Task The_dispatcher_survives_a_failed_poll()
    {
        await using var broken = new ServiceCollection().BuildServiceProvider();
        var dispatcher = ActivatorUtilities.CreateInstance<OutboxDispatcher<MessagingDbContext>>(_services, broken.GetRequiredService<IServiceScopeFactory>());

        Assert.Equal(0, await dispatcher.DispatchOnceAsync(Ct));
        var failed = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal("Reading the MessagingDbContext outbox failed; the next poll retries", failed.Message);
        Assert.IsType<InvalidOperationException>(failed.Exception);
    }

    [Fact]
    public async Task A_failed_poll_while_stopping_stops_the_dispatcher()
    {
        await using var broken = new ServiceCollection().BuildServiceProvider();
        var dispatcher = ActivatorUtilities.CreateInstance<OutboxDispatcher<MessagingDbContext>>(_services, broken.GetRequiredService<IServiceScopeFactory>());

        var stopped = await Assert.ThrowsAsync<OperationCanceledException>(() => dispatcher.DispatchOnceAsync(new CancellationToken(canceled: true)));
        Assert.IsType<InvalidOperationException>(stopped.InnerException);
        Assert.True(stopped.CancellationToken.IsCancellationRequested);
        Assert.Equal("The outbox dispatcher stopped during a poll.", stopped.Message);
        Assert.Empty(_logs.Entries);
    }

    [Fact]
    public async Task A_cancellation_while_stopping_goes_through_as_it_is()
    {
        var cancelled = new OperationCanceledException("cancelled");
        var dispatcher = ActivatorUtilities.CreateInstance<OutboxDispatcher<MessagingDbContext>>(_services, new ThrowingScopes(cancelled));

        Assert.Same(cancelled, await Assert.ThrowsAsync<OperationCanceledException>(() => dispatcher.DispatchOnceAsync(new CancellationToken(canceled: true))));
    }

    [Fact]
    public async Task The_dispatcher_drains_the_outbox_once_started()
    {
        var ping = await EnqueueAsync("hello");
        var dispatcher = _services.GetServices<IHostedService>().OfType<OutboxDispatcher<MessagingDbContext>>().Single();

        await dispatcher.StartAsync(Ct);
        var pause = await _clock.Sleeping.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System, Ct);
        await dispatcher.StopAsync(Ct);

        Assert.Equal([ping], _handler.Handled);
        Assert.Equal(TimeSpan.FromMilliseconds(10), pause);
    }

    [Fact]
    public async Task Messages_that_occurred_together_go_out_in_id_order()
    {
        var low = new Ping(new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1), Now, "low");
        var high = new Ping(new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2), Now, "high");
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
            db.Set<OutboxMessage>().AddRange(OutboxMessage.From(high), OutboxMessage.From(low));
            await db.SaveChangesAsync(Ct);
        }

        await ProcessAsync();

        Assert.Equal([low, high], _handler.Handled);
    }

    [Fact]
    public async Task The_dispatcher_takes_the_next_batch_at_once_and_waits_only_when_the_outbox_is_drained()
    {
        await using var slow = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection([new("Outbox:PollInterval", "01:00:00"), new("Outbox:BatchSize", "2")]).Build())
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton(_handler)
            .AddDbContext<MessagingDbContext>(options => options.UseNpgsql(_database.ConnectionString))
            .AddOutbox<MessagingDbContext>()
            .AddIntegrationEventHandler<Ping, PingHandler>()
            .BuildServiceProvider();
        async Task Enqueue(string text)
        {
            await using var scope = slow.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
            db.Set<OutboxMessage>().Add(OutboxMessage.From(new Ping(Guid.NewGuid(), Now, text)));
            await db.SaveChangesAsync(Ct);
        }
        foreach (var text in new[] { "one", "two", "three" })
            await Enqueue(text);
        var dispatcher = slow.GetServices<IHostedService>().OfType<OutboxDispatcher<MessagingDbContext>>().Single();

        await dispatcher.StartAsync(Ct);
        var pause = await _clock.Sleeping.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System, Ct);
        var handledBeforeThePause = _handler.Handled.Select(ping => ping.Text).Order(StringComparer.Ordinal).ToArray();
        await dispatcher.StopAsync(Ct);

        Assert.Equal(["one", "three", "two"], handledBeforeThePause);
        Assert.Equal(TimeSpan.FromHours(1), pause);
    }

    [Fact]
    public async Task A_message_waits_while_an_earlier_one_of_its_key_is_in_a_backoff_and_other_keys_go_out()
    {
        _handler.FailingTexts.Add("assigned");
        var assigned = await EnqueueAsync("assigned", Now.AddSeconds(-3), key: "item-1");
        var completed = await EnqueueAsync("completed", Now.AddSeconds(-2), key: "item-1");
        var other = await EnqueueAsync("other", Now.AddSeconds(-1), key: "item-2");
        var unkeyed = await EnqueueAsync("unkeyed");

        Assert.Equal(2, await ProcessAsync());
        Assert.Equal(1, await ProcessAsync());
        Assert.Equal([other, unkeyed], _handler.Handled);
        Assert.Null((await StoredAsync(completed.Id)).ProcessedAt);
        Assert.Equal(0, (await StoredAsync(completed.Id)).Attempts);

        _handler.FailingTexts.Clear();
        Assert.Equal(0, await ProcessAsync());
        _clock.SetUtcNow(Now.AddSeconds(2));
        Assert.Equal(2, await ProcessAsync());

        Assert.Equal([other, unkeyed, assigned, completed], _handler.Handled);
    }

    [Fact]
    public async Task A_message_given_up_holds_its_key_back_no_longer()
    {
        _handler.FailingTexts.Add("assigned");
        await EnqueueAsync("assigned", Now.AddSeconds(-2), key: "item-1");
        var completed = await EnqueueAsync("completed", Now.AddSeconds(-1), key: "item-1");

        Assert.Equal(1, await ProcessAsync());
        _clock.SetUtcNow(Now.AddMinutes(10));
        Assert.Equal(2, await ProcessAsync());

        Assert.Equal([completed], _handler.Handled);
    }

    [Fact]
    public async Task Two_dispatchers_at_once_publish_every_message_once_and_the_messages_of_an_item_in_order()
    {
        _handler.Yield = true;
        var enqueued = new List<Ping>();
        for (var i = 0; i < 40; i++)
            enqueued.Add(await EnqueueAsync($"message {i}", Now.AddSeconds(i - 40), key: $"item-{i % 4}"));
        async Task<int> DrainAsync()
        {
            var total = 0;
            for (var batch = await ProcessAsync(); batch > 0; batch = await ProcessAsync())
                total += batch;
            return total;
        }

        var processed = await Task.WhenAll(Task.Run(DrainAsync, Ct), Task.Run(DrainAsync, Ct));

        Assert.Equal(40, processed.Sum());
        Assert.Equal(enqueued.Select(ping => ping.Id).Order(), _handler.Handled.Select(ping => ping.Id).Order());
        foreach (var item in _handler.Handled.GroupBy(ping => ping.Key))
            Assert.Equal(item.OrderBy(ping => ping.OccurredAt), item);
    }

    [Fact]
    public async Task A_context_without_an_outbox_is_refused_by_name()
    {
        await using var db = new DbContext(new DbContextOptionsBuilder().UseNpgsql(_database.ConnectionString).Options);
        var processor = ActivatorUtilities.CreateInstance<OutboxProcessor<DbContext>>(_services, db);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => processor.ProcessBatchAsync(Ct));

        Assert.Equal("DbContext has no outbox: call AddOutbox on its model.", error.Message);
    }

    [Fact]
    public async Task A_key_longer_than_its_column_is_refused_when_the_message_is_made()
    {
        var error = Assert.Throws<ArgumentException>(() => OutboxMessage.From(new Ping(Guid.NewGuid(), Now, "long", new string('k', OutboxMessage.OrderingKeyMaxLength + 1))));

        Assert.StartsWith("The ordering key of Ping is longer than 100 characters.", error.Message, StringComparison.Ordinal);
        Assert.Equal("item-1", OutboxMessage.From(new Ping(Guid.NewGuid(), Now, "short", "item-1")).OrderingKey);
        var longest = new string('k', OutboxMessage.OrderingKeyMaxLength);
        Assert.Equal(longest, OutboxMessage.From(new Ping(Guid.NewGuid(), Now, "longest", longest)).OrderingKey);
        Assert.Null(OutboxMessage.From(new Ping(Guid.NewGuid(), Now, "none")).OrderingKey);
    }

    public ValueTask DisposeAsync() => _services.DisposeAsync();
}
