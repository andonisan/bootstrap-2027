using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.Messaging;

[Trait("Size", "medium")]
public sealed class MessagingRegistrationTests(TestDatabase database) : IClassFixture<TestDatabase>, IAsyncLifetime
{
    public async ValueTask InitializeAsync() => await database.ResetAsync(new MessagingDbContext(database.Options<MessagingDbContext>()));

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class Sink
    {
        public List<string> Texts { get; } = [];
    }

    private sealed class SinkHandler(Sink sink) : IIntegrationEventHandler<Ping>
    {
        public Task HandleAsync(Ping integrationEvent, CancellationToken cancellationToken)
        {
            sink.Texts.Add(integrationEvent.Text);
            return Task.CompletedTask;
        }
    }

    private ServiceProvider Outbox(params KeyValuePair<string, string?>[] settings)
    {
        return new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build())
            .AddDbContext<MessagingDbContext>(options => options.UseNpgsql(database.ConnectionString))
            .AddOutbox<MessagingDbContext>()
            .BuildServiceProvider();
    }

    [Fact]
    public async Task The_outbox_reads_its_options_from_the_Outbox_section_and_runs_on_its_own()
    {
        await using var services = Outbox(new("Outbox:BatchSize", "7"), new("Outbox:MaxAttempts", "3"));

        Assert.Equal(7, services.GetRequiredService<IOptions<OutboxOptions>>().Value.BatchSize);
        Assert.Equal(3, services.GetRequiredService<IOptions<OutboxOptions>>().Value.MaxAttempts);
        Assert.Same(TimeProvider.System, services.GetRequiredService<TimeProvider>());
        await using var scope = services.CreateAsyncScope();
        Assert.Equal(0, await scope.ServiceProvider.GetRequiredService<OutboxProcessor<MessagingDbContext>>().ProcessBatchAsync(Ct));
    }

    [Fact]
    public async Task A_handler_is_created_with_its_dependencies_for_each_event()
    {
        var sink = new Sink();
        await using var services = new ServiceCollection()
            .AddSingleton(sink)
            .AddIntegrationEventHandler<Ping, SinkHandler>()
            .BuildServiceProvider();

        await services.GetRequiredService<IntegrationEventPublisher>().PublishAsync(typeof(Ping).FullName!, """{"id":"00000000-0000-0000-0000-000000000001","occurredAt":"2027-03-01T09:00:00+00:00","text":"hi"}""", Ct);

        Assert.Equal(["hi"], sink.Texts);
    }
}
