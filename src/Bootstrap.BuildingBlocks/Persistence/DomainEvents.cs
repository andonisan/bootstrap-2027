using Bootstrap.BuildingBlocks.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Bootstrap.BuildingBlocks.Persistence;

public sealed record DomainEventSubscription(Type Event, Action<IDomainEvent> Handle);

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

    public static IReadOnlyList<IDomainEvent> RaisedDomainEvents(this DbContext db) =>
        [.. db.ChangeTracker.Entries<AggregateRoot>().SelectMany(entry => entry.Entity.DomainEvents)];

    public static void PublishDomainEvents(this DbContext db, IReadOnlyList<IDomainEvent> raised)
    {
        if (raised.Count == 0)
            return;
        var app = db.GetService<IDbContextOptions>().FindExtension<CoreOptionsExtension>()?.ApplicationServiceProvider;
        app?.GetService<DomainEventPublisher>()?.Publish(raised);
    }
}
