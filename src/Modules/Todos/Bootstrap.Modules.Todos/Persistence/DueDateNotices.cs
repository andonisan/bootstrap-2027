using Bootstrap.Modules.Todos.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Bootstrap.Modules.Todos.Persistence;

/// <summary>
/// The job that tells the other modules when an item is due soon or overdue: nothing in the data changes when a day
/// passes, so a clock has to look. Once a minute it loads up to <see cref="BatchSize"/> lists with an open item owed a
/// notice, lets each list raise them, and saves: the notice and the record that it was given go to the outbox and the item in one transaction. A list
/// changed by a request in between fails on its version, and the next run tries the batch again.
/// </summary>
internal sealed partial class DueDateNotices(IServiceScopeFactory scopes, TimeProvider clock, ILogger<DueDateNotices> logger) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    public const int BatchSize = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            await RunOnceAsync(stoppingToken);
            await Task.Delay(Interval, clock, stoppingToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>One batch of the lists owed a notice; how many notices it raised and saved.</summary>
    internal async Task<int> RunOnceAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TodosDbContext>();
            var now = clock.GetUtcNow();
            var today = DateOnly.FromDateTime(now.UtcDateTime);
            var lists = await OwedANoticeAsync(db, today, stoppingToken);
            foreach (var list in lists)
                list.NoticeDueDates(OccurredAt.From(now));
            var raised = lists.Sum(list => list.DomainEvents.Count);
            await db.SaveChangesAsync(stoppingToken);
            return raised;
        }
        catch (Exception error) when (!stoppingToken.IsCancellationRequested) // The job outlives a failed run (a list changed in between, the database restarting); the next run retries.
        {
            LogRunFailed(logger, error);
            return 0;
        }
    }

    private static Task<List<TodoList>> OwedANoticeAsync(TodosDbContext db, DateOnly today, CancellationToken cancellationToken)
    {
        var dueToday = DueDate.From(today);
        var dueAfterTomorrow = DueDate.From(today.AddDays(2));
        return db.Lists.Include(list => list.Items)
            .Where(list => list.Items.Any(item => item.CompletedAt == null && item.DueDate < dueAfterTomorrow
                && (item.DueDate < dueToday ? item.OverdueNoticeFor != item.DueDate : item.DueSoonNoticeFor != item.DueDate)))
            .OrderBy(list => list.Id)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Looking for due and overdue items failed; the next run retries")]
    private static partial void LogRunFailed(ILogger logger, Exception error);
}
