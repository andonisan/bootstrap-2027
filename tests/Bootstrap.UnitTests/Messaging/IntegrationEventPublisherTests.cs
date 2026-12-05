using System.Text.Json;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.UnitTests.Messaging;

public sealed class IntegrationEventPublisherTests
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed class SecondPingHandler : IIntegrationEventHandler<Ping>
    {
        public List<string> Texts { get; } = [];

        public Task HandleAsync(Ping integrationEvent, CancellationToken cancellationToken)
        {
            Texts.Add(integrationEvent.Text);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Every_handler_of_the_type_gets_the_event()
    {
        var first = new PingHandler();
        var second = new SecondPingHandler();
        await using var services = new ServiceCollection()
            .AddSingleton(first).AddSingleton(second)
            .AddIntegrationEventHandler<Ping, PingHandler>()
            .AddIntegrationEventHandler<Ping, SecondPingHandler>()
            .BuildServiceProvider();
        var ping = new Ping(Guid.NewGuid(), Now, "hello");

        var handled = await services.GetRequiredService<IntegrationEventPublisher>()
            .PublishAsync(typeof(Ping).FullName!, JsonSerializer.Serialize(ping, JsonSerializerOptions.Web), Ct);

        Assert.Equal(2, handled);
        Assert.Equal([ping], first.Handled);
        Assert.Equal(["hello"], second.Texts);
    }

    [Fact]
    public async Task An_event_nobody_subscribes_to_reaches_no_one()
    {
        await using var services = new ServiceCollection().AddIntegrationEventHandler<Ping, PingHandler>().BuildServiceProvider();

        Assert.Equal(0, await services.GetRequiredService<IntegrationEventPublisher>().PublishAsync("Some.Other.Event", "{}", Ct));
    }

    [Fact]
    public async Task A_null_payload_is_an_error_for_the_outbox_to_record()
    {
        await using var services = new ServiceCollection().AddIntegrationEventHandler<Ping, PingHandler>().BuildServiceProvider();

        var error = await Assert.ThrowsAsync<JsonException>(() =>
            services.GetRequiredService<IntegrationEventPublisher>().PublishAsync(typeof(Ping).FullName!, "null", Ct));

        Assert.Equal("The payload of Ping is null.", error.Message);
    }
}
