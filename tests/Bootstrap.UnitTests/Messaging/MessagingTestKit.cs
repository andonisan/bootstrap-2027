using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bootstrap.UnitTests.Messaging;

internal sealed record Ping(Guid Id, DateTimeOffset OccurredAt, string Text) : IIntegrationEvent;

internal sealed record Pinged(string Text) : IDomainEvent;

internal sealed class Pinger : Entity
{
    public Guid Id { get; private set; } = Guid.NewGuid();

    public void Ping(string text) => Raise(new Pinged(text));
}

internal sealed class MessagingDbContext(DbContextOptions<MessagingDbContext> options) : DbContext(options)
{
    public DbSet<Pinger> Pingers => Set<Pinger>();

    public static MessagingDbContext Create(string database) =>
        new(new DbContextOptionsBuilder<MessagingDbContext>().UseInMemoryDatabase(database).Options);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Pinger>().Ignore(pinger => pinger.DomainEvents);
        modelBuilder.AddOutbox().AddInbox();
    }
}

/// <summary>A fixed time. A timer never fires on its own: <see cref="Sleeping"/> completes when the first one is created, with its due time.</summary>
internal sealed class Clock(DateTimeOffset now) : TimeProvider
{
    private readonly TaskCompletionSource<TimeSpan> _sleeping = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public DateTimeOffset Now { get; set; } = now;

    public Task<TimeSpan> Sleeping => _sleeping.Task;

    public override DateTimeOffset GetUtcNow() => Now;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _sleeping.TrySetResult(dueTime);
        return new IdleTimer();
    }

    private sealed class IdleTimer : ITimer
    {
        public bool Change(TimeSpan dueTime, TimeSpan period) => true;

        public void Dispose()
        {
            // An idle timer holds nothing.
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}

/// <summary>Records what it handles, and throws while <see cref="Failures"/> is above zero.</summary>
internal sealed class PingHandler : IIntegrationEventHandler<Ping>
{
    public List<Ping> Handled { get; } = [];

    public int Failures { get; set; }

    public Task HandleAsync(Ping integrationEvent, CancellationToken cancellationToken)
    {
        if (Failures > 0)
        {
            Failures--;
            throw new InvalidOperationException("The mail server is down.");
        }
        Handled.Add(integrationEvent);
        return Task.CompletedTask;
    }
}

internal sealed record LogEntry(LogLevel Level, string Message, Exception? Exception);

internal sealed class RecordingLoggerProvider : ILoggerProvider
{
    public List<LogEntry> Entries { get; } = [];

    public ILogger CreateLogger(string categoryName) => new Recorder(Entries);

    public void Dispose()
    {
        // Nothing to release: the entries stay for the test to read.
    }

    private sealed class Recorder(List<LogEntry> entries) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (entries)
                entries.Add(new LogEntry(logLevel, formatter(state, exception), exception));
        }
    }
}

/// <summary>A scope factory that throws the given exception, as a database cut off by the host stopping does.</summary>
internal sealed class ThrowingScopes(Exception error) : IServiceScopeFactory
{
    public IServiceScope CreateScope() => throw error;
}
