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
    public async Task A_null_payload_is_a_poison_message()
    {
        await using var services = new ServiceCollection().AddIntegrationEventHandler<Ping, PingHandler>().BuildServiceProvider();

        var error = await Assert.ThrowsAsync<PoisonMessageException>(() =>
            services.GetRequiredService<IntegrationEventPublisher>().PublishAsync(typeof(Ping).FullName!, "null", Ct));

        Assert.Equal("The payload of Ping is null.", error.Message);
        Assert.Null(error.InnerException);
    }

    [Fact]
    public async Task A_payload_that_is_not_json_is_a_poison_message_with_the_reason()
    {
        var handler = new PingHandler();
        await using var services = new ServiceCollection().AddSingleton(handler).AddIntegrationEventHandler<Ping, PingHandler>().BuildServiceProvider();

        var error = await Assert.ThrowsAsync<PoisonMessageException>(() =>
            services.GetRequiredService<IntegrationEventPublisher>().PublishAsync(typeof(Ping).FullName!, "not json", Ct));

        Assert.Equal($"The payload of Ping cannot be read: {error.InnerException!.Message}", error.Message);
        Assert.IsType<JsonException>(error.InnerException, exactMatch: false);
        Assert.Empty(handler.Handled);
    }

    [Fact]
    public void A_payload_its_type_cannot_be_read_from_is_a_poison_message()
    {
        var error = Assert.Throws<PoisonMessageException>(() => IntegrationEventPublisher.Read<Unreadable>("""{"thing":{}}"""));

        Assert.IsType<NotSupportedException>(error.InnerException);
        Assert.StartsWith("The payload of Unreadable cannot be read: ", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_payload_that_reads_is_the_event()
    {
        var ping = new Ping(Guid.CreateVersion7(), DateTimeOffset.UnixEpoch, "hi");

        Assert.Equal(ping, IntegrationEventPublisher.Read<Ping>(JsonSerializer.Serialize(ping, JsonSerializerOptions.Web)));
    }

    private sealed record Unreadable(IDisposable? Thing);
}
