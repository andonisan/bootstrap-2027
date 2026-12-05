using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// Publishes one batch of a module's due outbox messages and records each attempt. The poll emits no span; each
/// message's publish and the save of its attempt run under its own <c>process</c> span (<see cref="MessagingTelemetry"/>).
/// </summary>
public sealed partial class OutboxProcessor<TContext>(
    TContext db, IntegrationEventPublisher publisher, TimeProvider clock, IOptions<OutboxOptions> options, ILogger<OutboxProcessor<TContext>> logger)
    where TContext : DbContext
{
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = clock.GetUtcNow();
        var due = await MessagingTelemetry.UnobservedAsync(() => db.Set<OutboxMessage>()
            .Where(message => message.ProcessedAt == null && message.FailedAt == null && message.NextAttemptAt <= now)
            .OrderBy(message => message.OccurredAt).ThenBy(message => message.Id)
            .Take(settings.BatchSize)
            .ToListAsync(cancellationToken));

        foreach (var message in due)
        {
            using var activity = MessagingTelemetry.StartProcess(message);
            await DispatchAsync(message, settings, activity, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
        return due.Count;
    }

    private async Task DispatchAsync(OutboxMessage message, OutboxOptions settings, Activity? activity, CancellationToken cancellationToken)
    {
        try
        {
            await publisher.PublishAsync(message.Type, message.Payload, cancellationToken);
            message.MarkProcessed(clock.GetUtcNow());
        }
        catch (PoisonMessageException error)
        {
            MessagingTelemetry.Failed(activity, error);
            message.MarkPoisoned(error, clock.GetUtcNow());
            LogPoisoned(logger, error, message.Type, message.Id);
        }
        catch (Exception error) when (!cancellationToken.IsCancellationRequested) // Any other failure may pass (a timeout, a server down): retried after a backoff.
        {
            MessagingTelemetry.Failed(activity, error);
            message.MarkFailed(error, clock.GetUtcNow(), settings);
            if (message.FailedAt is null)
                LogRetry(logger, error, message.Type, message.Id, message.Attempts, message.NextAttemptAt);
            else
                LogGaveUp(logger, error, message.Type, message.Id, message.Attempts);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {Type} {Id} failed on attempt {Attempts}; next attempt at {NextAttemptAt}")]
    private static partial void LogRetry(ILogger logger, Exception error, string type, Guid id, int attempts, DateTimeOffset nextAttemptAt);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {Type} {Id} cannot be read and is given up without a retry")]
    private static partial void LogPoisoned(ILogger logger, Exception error, string type, Guid id);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {Type} {Id} failed {Attempts} times and is given up")]
    private static partial void LogGaveUp(ILogger logger, Exception error, string type, Guid id, int attempts);
}
