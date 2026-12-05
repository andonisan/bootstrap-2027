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
            services.GetRequiredService<THandler>().HandleAsync(Read<TEvent>(payload), cancellationToken);

    /// <summary>The event in the payload. A payload that does not read as <typeparamref name="TEvent"/> is a poison message.</summary>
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
