using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>Counts the outbox dispatcher's reads of the Todos outbox, so a test can wait for some polls without a timer.</summary>
public sealed class OutboxPolls : DbCommandInterceptor
{
    private readonly Lock _gate = new();
    private readonly List<(int Count, TaskCompletionSource Done)> _waiters = [];
    private int _count;

    /// <summary>Completes once <paramref name="polls"/> more reads have finished after this call.</summary>
    public Task NextAsync(int polls, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
            _waiters.Add((_count + polls, done));
        return done.Task.WaitAsync(timeout, cancellationToken);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        if (command.CommandText.Contains("FROM [todos].[OutboxMessages]", StringComparison.Ordinal))
        {
            lock (_gate)
            {
                _count++;
                foreach (var waiter in _waiters.Where(waiter => waiter.Count <= _count).ToArray())
                {
                    waiter.Done.TrySetResult();
                    _waiters.Remove(waiter);
                }
            }
        }
        return ValueTask.FromResult(result);
    }
}
