using Bootstrap.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bootstrap.BuildingBlocks.Persistence;

/// <summary>One handler of one domain event type.</summary>
public sealed record DomainEventSubscription(Type Event, Action<IDomainEvent> Handle);

/// <summary>Hands the domain events of a save to their handlers, in the order they were raised.</summary>
public sealed class DomainEventPublisher(IEnumerable<DomainEventSubscription> subscriptions)
{
    private readonly DomainEventSubscription[] _subscriptions = [.. subscriptions];

    public void Publish(IEnumerable<IDomainEvent> raised)
    {
        foreach (var domainEvent in raised)
        {
            foreach (var subscription in _subscriptions.Where(subscription => subscription.Event.IsInstanceOfType(domainEvent)))
                subscription.Handle(domainEvent);
        }
    }
}

/// <summary>
/// The domain events a module's DbContext saves, published in process after the save. The DbContext takes them before it
/// moves them to the outbox, saves, and then publishes them: a save that fails publishes nothing.
/// </summary>
public static class DomainEvents
{
    public static IServiceCollection AddDomainEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : IDomainEvent
        where THandler : class, IDomainEventHandler<TEvent>
    {
        services.TryAddSingleton<DomainEventPublisher>();
        services.TryAddSingleton<THandler>();
        services.AddSingleton(provider =>
        {
            var handler = provider.GetRequiredService<THandler>();
            return new DomainEventSubscription(typeof(TEvent), domainEvent => handler.Handle((TEvent)domainEvent));
        });
        return services;
    }

    /// <summary>The domain events the tracked aggregates hold now, before the outbox takes them.</summary>
    public static IReadOnlyList<IDomainEvent> RaisedDomainEvents(this DbContext db) =>
        [.. db.ChangeTracker.Entries<AggregateRoot>().SelectMany(entry => entry.Entity.DomainEvents)];

    /// <summary>
    /// Publishes <paramref name="raised"/> to the handlers registered in the app. A DbContext built outside the app, as a
    /// migration or a test builds one, has no app services and publishes nothing.
    /// </summary>
    public static void PublishDomainEvents(this DbContext db, IReadOnlyList<IDomainEvent> raised)
    {
        if (raised.Count == 0)
            return;
        var app = db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider;
        app?.GetService<DomainEventPublisher>()?.Publish(raised);
    }
}
