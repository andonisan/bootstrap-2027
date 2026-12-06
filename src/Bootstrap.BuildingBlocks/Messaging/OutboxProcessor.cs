using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// Publishes one batch of a module's due outbox messages, one message at a time, and records each attempt. A message
/// waits while an earlier one with the same <see cref="OutboxMessage.OrderingKey"/> is pending, in a backoff included, so
/// the events of one item reach the consumers in the order they occurred. The poll emits no span; each message's publish
/// and the save of its attempt run under its own <c>process</c> span (<see cref="MessagingTelemetry"/>).
/// </summary>
public sealed partial class OutboxProcessor<TContext>(
    TContext db, IntegrationEventPublisher publisher, TimeProvider clock, IOptions<OutboxOptions> options, ILogger<OutboxProcessor<TContext>> logger)
    where TContext : DbContext
{
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var claim = ClaimSql(db);
        var processed = 0;
        while (processed < settings.BatchSize && await NextAsync(claim, cancellationToken) is { } message)
        {
            using var activity = MessagingTelemetry.StartProcess(message);
            await DispatchAsync(message, settings, activity, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            processed++;
        }
        return processed;
    }

    private async Task<OutboxMessage?> NextAsync(string claim, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var next = await MessagingTelemetry.UnobservedAsync(() => db.Set<OutboxMessage>().FromSqlRaw(claim, now).ToListAsync(cancellationToken));
        return next.SingleOrDefault();
    }

    /// <summary>The oldest due message with no earlier pending one of its key; a message given up waits for a person, not its key.</summary>
    private static string ClaimSql(DbContext db)
    {
        var entity = db.Model.FindEntityType(typeof(OutboxMessage)) ?? throw new InvalidOperationException($"{db.GetType().Name} has no outbox: call AddOutbox on its model.");
        var table = $"[{entity.GetSchema() ?? "dbo"}].[{entity.GetTableName()}]";
        return $$"""
            SELECT TOP (1) * FROM {{table}} AS m
            WHERE m.ProcessedAt IS NULL AND m.FailedAt IS NULL AND m.NextAttemptAt <= {0}
              AND (m.OrderingKey IS NULL OR NOT EXISTS (
                SELECT 1 FROM {{table}} AS earlier
                WHERE earlier.OrderingKey = m.OrderingKey AND earlier.ProcessedAt IS NULL AND earlier.FailedAt IS NULL
                  AND (earlier.OccurredAt < m.OccurredAt OR (earlier.OccurredAt = m.OccurredAt AND earlier.Id < m.Id))))
            ORDER BY m.OccurredAt, m.Id
            """;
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
