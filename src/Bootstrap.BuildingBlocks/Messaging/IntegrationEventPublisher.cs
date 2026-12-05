using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>One handler of one event type, registered by <see cref="MessagingExtensions.AddIntegrationEventHandler{TEvent, THandler}"/>.</summary>
public sealed record IntegrationEventSubscription(string EventName, Func<IServiceProvider, string, CancellationToken, Task> Handle);

/// <summary>
/// Publishes in process: every handler of the event's type runs in its own scope, one after the other.
/// An event nobody subscribes to is published to no one, which is not an error.
/// </summary>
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
        {
            var integrationEvent = JsonSerializer.Deserialize<TEvent>(payload, IntegrationEventName.Json)
                ?? throw new JsonException($"The payload of {typeof(TEvent).Name} is null.");
            return services.GetRequiredService<THandler>().HandleAsync(integrationEvent, cancellationToken);
        };
}
