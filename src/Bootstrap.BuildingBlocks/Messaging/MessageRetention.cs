using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// The background worker that deletes a module's processed outbox and inbox rows once they are older than the retention:
/// at start, then once per purge interval, in batches. A context without one of the tables skips it. Looking for rows
/// emits no span; only a delete does.
/// </summary>
public sealed partial class MessageRetention<TContext>(
    IServiceScopeFactory scopes, TimeProvider clock, IOptions<MessageRetentionOptions> options, ILogger<MessageRetention<TContext>> logger)
    : BackgroundService
    where TContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await PurgeOnceAsync(stoppingToken);
            await Task.Delay(options.Value.PurgeInterval, clock, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    internal async Task<int> PurgeOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TContext>();
            var settings = options.Value;
            var before = clock.GetUtcNow() - settings.Retention;
            var purged = 0;
            if (db.Model.FindEntityType(typeof(OutboxMessage)) is not null)
                purged += await DeleteAsync(db, db.Set<OutboxMessage>().Where(message => message.ProcessedAt < before), settings.BatchSize, stoppingToken);
            if (db.Model.FindEntityType(typeof(InboxMessage)) is not null)
                purged += await DeleteAsync(db, db.Set<InboxMessage>().Where(message => message.ProcessedAt < before), settings.BatchSize, stoppingToken);
            if (purged > 0)
                LogPurged(logger, purged, typeof(TContext).Name, before);
            return purged;
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested) // The worker outlives a failed purge (the database restarting); the next one retries.
        {
            LogPurgeFailed(logger, error, typeof(TContext).Name);
            return 0;
        }
        catch (Exception error) when (error is not OperationCanceledException) // Stopping cuts SQL off with a SqlException; the host takes only a cancellation as a clean stop.
        {
            throw new OperationCanceledException("The retention worker stopped during a purge.", error, stoppingToken);
        }
    }

    private static async Task<int> DeleteAsync<TRow>(TContext db, IQueryable<TRow> rows, int batchSize, CancellationToken cancellationToken)
        where TRow : class
    {
        var deleted = 0;
        while (true)
        {
            var batch = await MessagingTelemetry.UnobservedAsync(() => rows.Take(batchSize).ToListAsync(cancellationToken));
            if (batch.Count == 0)
                return deleted;
            db.RemoveRange(batch);
            await db.SaveChangesAsync(cancellationToken); // Saving detaches the deleted rows: the tracker stays empty between batches.
            deleted += batch.Count;
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Deleted {Count} processed {Context} messages from before {Before}")]
    private static partial void LogPurged(ILogger logger, int count, string context, DateTimeOffset before);

    [LoggerMessage(Level = LogLevel.Error, Message = "Deleting the old {Context} messages failed; the next purge retries")]
    private static partial void LogPurgeFailed(ILogger logger, Exception error, string context);
}
