using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.BuildingBlocks.Messaging;

public sealed record IntegrationEventSubscription(string EventName, Func<IServiceProvider, string, CancellationToken, Task> Handle);

public sealed class IntegrationEventPublisher(IServiceScopeFactory scopes, IEnumerable<IntegrationEventSubscription> subscriptions)
{
    private readonly ILookup<string, IntegrationEventSubscription> _byName = subscriptions.ToLookup(s => s.EventName, StringComparer.Ordinal);

    public async Task<int> PublishAsync(string eventName, string payload, CancellationToken cancellationToken)
    {
        var handlers = _byName[eventName].ToArray();
        foreach (var handler in handlers)
        {
            await using var scope = scopes.CreateAsyncScope();
            await handler.Handle(scope.ServiceProvider, payload, cancellationToken);
        }
        return handlers.Length;
    }

    internal static Func<IServiceProvider, string, CancellationToken, Task> Handler<TEvent, THandler>()
        where TEvent : IIntegrationEvent
        where THandler : IIntegrationEventHandler<TEvent> =>
        (services, payload, cancellationToken) =>
            services.GetRequiredService<THandler>().HandleAsync(Read<TEvent>(payload), cancellationToken);

    internal static TEvent Read<TEvent>(string payload)
    {
        TEvent? integrationEvent;
        try
        {
            integrationEvent = JsonSerializer.Deserialize<TEvent>(payload, IntegrationEventName.Json);
        }
        catch (Exception error) when (error is JsonException or NotSupportedException)
        {
            throw new PoisonMessageException($"The payload of {typeof(TEvent).Name} cannot be read: {error.Message}", error);
        }
        return integrationEvent ?? throw new PoisonMessageException($"The payload of {typeof(TEvent).Name} is null.");
    }
}
