using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.BuildingBlocks.Messaging;

public static class MessagingExtensions
{
    /// <summary>Registers the dispatcher that drains the outbox table of <typeparamref name="TContext"/>.</summary>
    public static IServiceCollection AddOutbox<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddOptions<OutboxOptions>().BindConfiguration(OutboxOptions.Section).ValidateWith(new OutboxOptionsValidator()).ValidateOnStart();
        services.TryAddSingleton<IntegrationEventPublisher>();
        services.AddScoped<OutboxProcessor<TContext>>();
        services.AddHostedService<OutboxDispatcher<TContext>>();
        return services.AddMessageRetention<TContext>();
    }

    /// <summary>Registers the worker that deletes the processed outbox and inbox rows of <typeparamref name="TContext"/> after the retention.</summary>
    public static IServiceCollection AddMessageRetention<TContext>(this IServiceCollection services)
        where TContext : DbContext
    {
        services.AddOptions<MessageRetentionOptions>().BindConfiguration(MessageRetentionOptions.Section).ValidateWith(new MessageRetentionOptionsValidator()).ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, MessageRetention<TContext>>());
        return services;
    }

    public static IServiceCollection AddIntegrationEventHandler<TEvent, THandler>(this IServiceCollection services)
        where TEvent : IIntegrationEvent
        where THandler : class, IIntegrationEventHandler<TEvent>
    {
        services.TryAddSingleton<IntegrationEventPublisher>();
        services.TryAddScoped<THandler>();
        services.AddSingleton(new IntegrationEventSubscription(IntegrationEventName.Of(typeof(TEvent)), IntegrationEventPublisher.Handler<TEvent, THandler>()));
        return services;
    }

    public static ModelBuilder AddOutbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("OutboxMessages");
            outbox.Property(message => message.Id).ValueGeneratedNever();
            outbox.Property(message => message.Type).HasMaxLength(OutboxMessage.TypeMaxLength);
            outbox.Property(message => message.LastError).HasMaxLength(OutboxMessage.ErrorMaxLength);
            outbox.Property(message => message.TraceParent).HasMaxLength(OutboxMessage.TraceParentMaxLength).IsUnicode(false);
            outbox.Property(message => message.TraceState).HasMaxLength(OutboxMessage.TraceStateMaxLength).IsUnicode(false);
            outbox.Property(message => message.OrderingKey).HasMaxLength(OutboxMessage.OrderingKeyMaxLength);
            outbox.HasIndex(message => new { message.NextAttemptAt, message.OccurredAt }).HasFilter("[ProcessedAt] IS NULL AND [FailedAt] IS NULL");
            outbox.HasIndex(message => new { message.OrderingKey, message.OccurredAt }).HasFilter("[ProcessedAt] IS NULL AND [FailedAt] IS NULL AND [OrderingKey] IS NOT NULL");
        });
        return modelBuilder;
    }

    public static ModelBuilder AddInbox(this ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InboxMessage>(inbox =>
        {
            inbox.ToTable("InboxMessages");
            inbox.HasKey(message => new { message.MessageId, message.Handler });
            inbox.Property(message => message.Handler).HasMaxLength(InboxMessage.HandlerMaxLength);
        });
        return modelBuilder;
    }

    /// <summary>
    /// Moves the domain events of the tracked entities into the outbox, mapped to integration events, so the
    /// caller's next SaveChanges writes them in the same transaction as the change that raised them.
    /// </summary>
    public static void EnqueueIntegrationEvents(this DbContext db, Func<IDomainEvent, IIntegrationEvent?> map)
    {
        var entities = db.ChangeTracker.Entries<AggregateRoot>().Select(entry => entry.Entity).ToArray();
        foreach (var entity in entities)
        {
            foreach (var integrationEvent in entity.DomainEvents.Select(map).OfType<IIntegrationEvent>())
                db.Set<OutboxMessage>().Add(OutboxMessage.From(integrationEvent));
            entity.ClearDomainEvents();
        }
    }
}
