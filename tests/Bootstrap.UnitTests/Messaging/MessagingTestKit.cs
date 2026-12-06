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

internal sealed class PingHandler : IIntegrationEventHandler<Ping>
{
    private readonly Lock _lock = new();

    public List<Ping> Handled { get; } = [];

    public int Failures { get; set; }

    public HashSet<string> FailingTexts { get; } = new(StringComparer.Ordinal);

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

    public void Dispose() => GC.SuppressFinalize(this);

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

internal sealed class ThrowingScopes(Exception error) : IServiceScopeFactory
{
    public IServiceScope CreateScope() => throw error;
}
