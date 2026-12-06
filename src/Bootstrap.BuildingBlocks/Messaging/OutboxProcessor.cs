using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Messaging;

public sealed partial class OutboxProcessor<TContext>(
    TContext db, IntegrationEventPublisher publisher, TimeProvider clock, IOptions<OutboxOptions> options, ILogger<OutboxProcessor<TContext>> logger)
    where TContext : DbContext
{
    public async Task<int> ProcessBatchAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var claim = ClaimNextSql(db);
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

    private static string ClaimNextSql(DbContext db)
    {
        if (db.Model.FindEntityType(typeof(OutboxMessage)) is not { } entity || entity.GetTableName() is not { } name)
            throw new InvalidOperationException($"{db.GetType().Name} has no outbox: call AddOutbox on its model.");
        var sql = db.GetService<ISqlGenerationHelper>();
        var stored = StoreObjectIdentifier.Table(name, entity.GetSchema());
        var table = sql.DelimitIdentifier(name, entity.GetSchema());
        string Column(string property) => entity.FindProperty(property)?.GetColumnName(stored) is { } column
            ? sql.DelimitIdentifier(column)
            : throw new InvalidOperationException($"The outbox of {db.GetType().Name} has no column for {property}.");
        var (id, occurredAt, orderingKey) = (Column(nameof(OutboxMessage.Id)), Column(nameof(OutboxMessage.OccurredAt)), Column(nameof(OutboxMessage.OrderingKey)));
        var (processedAt, failedAt) = (Column(nameof(OutboxMessage.ProcessedAt)), Column(nameof(OutboxMessage.FailedAt)));
        return $$"""
            SELECT m.* FROM {{table}} AS m
            WHERE m.{{processedAt}} IS NULL AND m.{{failedAt}} IS NULL AND m.{{Column(nameof(OutboxMessage.NextAttemptAt))}} <= {0}
              AND (m.{{orderingKey}} IS NULL OR NOT EXISTS (
                SELECT 1 FROM {{table}} AS earlier
                WHERE earlier.{{orderingKey}} = m.{{orderingKey}} AND earlier.{{processedAt}} IS NULL AND earlier.{{failedAt}} IS NULL
                  AND (earlier.{{occurredAt}}, earlier.{{id}}) < (m.{{occurredAt}}, m.{{id}})))
            ORDER BY m.{{occurredAt}}, m.{{id}}
            LIMIT 1
            FOR UPDATE OF m SKIP LOCKED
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
        catch (Exception error) when (!cancellationToken.IsCancellationRequested)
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
