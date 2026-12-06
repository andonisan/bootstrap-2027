using Bootstrap.BuildingBlocks.Domain;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace Bootstrap.UnitTests.Messaging;

internal sealed record Ping(Guid Id, DateTimeOffset OccurredAt, string Text, string? Key = null) : IIntegrationEvent
{
    string? IIntegrationEvent.OrderingKey => Key;
}

internal sealed record Pinged(string Text) : IDomainEvent;

internal sealed class Pinger : AggregateRoot
{
    public Guid Id { get; private set; } = Guid.NewGuid();

    public void Ping(string text) => Raise(new Pinged(text));
}

internal sealed class MessagingDbContext(DbContextOptions<MessagingDbContext> options) : DbContext(options)
{
    public DbSet<Pinger> Pingers => Set<Pinger>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Pinger>().Ignore(pinger => pinger.DomainEvents);
        modelBuilder.AddOutbox().AddInbox();
    }
}

/// <summary>
/// A FakeTimeProvider that tells when the code under test starts waiting: <see cref="Sleeping"/> completes when the first
/// timer is created, with its due time. Time moves only when a test moves it, so the timer never fires on its own.
/// </summary>
internal sealed class Clock(DateTimeOffset now) : FakeTimeProvider(now)
{
    private readonly TaskCompletionSource<TimeSpan> _sleeping = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Task<TimeSpan> Sleeping => _sleeping.Task;

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        _sleeping.TrySetResult(dueTime);
        return base.CreateTimer(callback, state, dueTime, period);
    }
}

/// <summary>Records what it handles, and throws while <see cref="Failures"/> is above zero or the text is in <see cref="FailingTexts"/>.</summary>
internal sealed class PingHandler : IIntegrationEventHandler<Ping>
{
    private readonly Lock _lock = new();

    public List<Ping> Handled { get; } = [];

    public int Failures { get; set; }

    public HashSet<string> FailingTexts { get; } = new(StringComparer.Ordinal);

    /// <summary>Yields before handling, so two dispatchers interleave.</summary>
    public bool Yield { get; set; }

    public async Task HandleAsync(Ping integrationEvent, CancellationToken cancellationToken)
    {
        if (Yield)
            await Task.Yield();
        lock (_lock)
        {
            if (Failures > 0 || FailingTexts.Contains(integrationEvent.Text))
            {
                Failures = Math.Max(Failures - 1, 0);
                throw new InvalidOperationException("The mail server is down.");
            }
            Handled.Add(integrationEvent);
        }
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
