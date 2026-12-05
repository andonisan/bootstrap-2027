using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>The background worker that drains one module's outbox: a batch at a time, and a pause when it is empty.</summary>
public sealed partial class OutboxDispatcher<TContext>(
    IServiceScopeFactory scopes, TimeProvider clock, IOptions<OutboxOptions> options, ILogger<OutboxDispatcher<TContext>> logger)
    : BackgroundService
    where TContext : DbContext
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var processed = await DispatchOnceAsync(stoppingToken);
            if (processed < options.Value.BatchSize)
                await Task.Delay(options.Value.PollInterval, clock, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    internal async Task<int> DispatchOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<OutboxProcessor<TContext>>().ProcessBatchAsync(stoppingToken);
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested) // The worker outlives a failed poll (the database restarting); the next poll retries.
        {
            LogPollFailed(logger, error, typeof(TContext).Name);
            return 0;
        }
        catch (Exception error) when (error is not OperationCanceledException) // Stopping cuts SQL off with a SqlException; the host takes only a cancellation as a clean stop.
        {
            throw new OperationCanceledException("The outbox dispatcher stopped during a poll.", error, stoppingToken);
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Reading the {Context} outbox failed; the next poll retries")]
    private static partial void LogPollFailed(ILogger logger, Exception error, string context);
}
