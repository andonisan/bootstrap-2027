using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// Publishes one batch of a module's due outbox messages, one message at a time, and records each attempt. A message
/// waits while an earlier one with the same <see cref="OutboxMessage.OrderingKey"/> is pending, in a backoff included, so
/// the events of one item reach the consumers in the order they occurred. Each message is claimed, published and recorded
/// in one transaction, under an update lock that another dispatcher skips (READPAST), so two dispatchers never publish the
/// same message. The poll emits no span; each message's publish and the save of its attempt run under its own
/// <c>process</c> span (<see cref="MessagingTelemetry"/>).
/// </summary>
public sealed partial class OutboxProcessor<TContext>(
    TContext db, IntegrationEventPublisher publisher, TimeProvider clock, IOptions<OutboxOptions> options, ILogger<OutboxProcessor<TContext>> logger)
    where TContext : DbContext
{
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var claim = SqlServerClaimNext(db);
        var strategy = db.Database.CreateExecutionStrategy();
        var processed = 0;
        while (processed < settings.BatchSize && await strategy.ExecuteAsync(token => ProcessNextAsync(claim, settings, token), cancellationToken))
            processed++;
        return processed;
    }

    private async Task<bool> ProcessNextAsync(string claim, OutboxOptions settings, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        if (await ClaimNextAsync(claim, cancellationToken) is not { } message)
            return false;
        using var activity = MessagingTelemetry.StartProcess(message);
        await DispatchAsync(message, settings, activity, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private async Task<OutboxMessage?> ClaimNextAsync(string claim, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var claimed = await MessagingTelemetry.UnobservedAsync(() => db.Set<OutboxMessage>().FromSqlRaw(claim, now).ToListAsync(cancellationToken));
        return claimed is [var message] ? message : null;
    }

    /// <summary>
    /// The one T-SQL of the outbox: the oldest due message with no earlier pending one of its key, under UPDLOCK and READPAST.
    /// A message given up waits for a person, not its key.
    /// </summary>
    private static string SqlServerClaimNext(DbContext db)
    {
        if (db.Model.FindEntityType(typeof(OutboxMessage)) is not { } entity || entity.GetTableName() is not { } name)
            throw new InvalidOperationException($"{db.GetType().Name} has no outbox: call AddOutbox on its model.");
        var table = db.GetService<ISqlGenerationHelper>().DelimitIdentifier(name, entity.GetSchema());
        return $$"""
            SELECT TOP (1) * FROM {{table}} AS m WITH (UPDLOCK, READPAST, ROWLOCK)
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
