using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Contracts;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.UnitTests.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bootstrap.UnitTests.Todos;

[Trait("Size", "medium")]
public sealed class DueDateNoticesJobTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateOnly Today = DateOnly.FromDateTime(A.Now.UtcDateTime);

    private readonly TestDatabase _database;
    private readonly Clock _clock = new(A.Now);
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ServiceProvider _services;

    public DueDateNoticesJobTests(TestDatabase database)
    {
        _database = database;
        _services = new ServiceCollection()
            .AddLogging(logging => logging.AddProvider(_logs))
            .AddDbContext<TodosDbContext>(options => options.UseNpgsql(database.ConnectionString))
            .BuildServiceProvider();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await _database.ResetAsync(new TodosDbContext(_database.Options<TodosDbContext>()));

    public ValueTask DisposeAsync() => _services.DisposeAsync();

    private DueDateNotices Job(IServiceScopeFactory? scopes = null) =>
        new(scopes ?? _services.GetRequiredService<IServiceScopeFactory>(), _clock, _services.GetRequiredService<ILogger<DueDateNotices>>());

    private async Task<string[]> OutboxTypesAsync()
    {
        await using var db = new TodosDbContext(_database.Options<TodosDbContext>());
        return [.. (await db.Outbox.Select(message => message.Type).ToListAsync(Ct)).Where(type => !type.EndsWith(nameof(Assignment), StringComparison.Ordinal)).Order(StringComparer.Ordinal)];
    }

    [Fact]
    public async Task Each_notice_goes_to_the_outbox_once_and_overdue_follows_when_the_day_passes()
    {
        await using (var db = new TodosDbContext(_database.Options<TodosDbContext>()))
        {
            var list = A.List();
            A.AddTo(list, "Pay the rent", Today.AddDays(1), "ana");
            A.AddTo(list, "Paint the fence", Today.AddDays(5), "ana");
            var done = A.AddTo(list, "Call the bank", Today.AddDays(-1), "ana");
            list.CompleteItem(done.Id, CompletedAt.From(A.Now)).OrThrow();
            db.Lists.Add(list);
            await db.SaveChangesAsync(Ct);
        }

        Assert.Equal(1, await Job().RunOnceAsync(Ct));
        Assert.Equal(0, await Job().RunOnceAsync(Ct));
        _clock.SetUtcNow(A.Now.AddDays(2));
        Assert.Equal(1, await Job().RunOnceAsync(Ct));

        Assert.Equal([typeof(Completion).FullName!, typeof(DueSoonNotice).FullName!, typeof(OverdueNotice).FullName!], await OutboxTypesAsync());
    }

    [Fact]
    public async Task A_failed_run_is_logged_and_the_job_keeps_going()
    {
        Assert.Equal(0, await Job(new ThrowingScopes(new InvalidOperationException("down"))).RunOnceAsync(Ct));

        var failed = Assert.Single(_logs.Entries, entry => entry.Level == LogLevel.Error);
        Assert.Equal("Looking for due and overdue items failed; the next run retries", failed.Message);
    }

    [Fact]
    public async Task The_job_runs_at_start_and_then_waits_its_interval()
    {
        var job = Job();

        await job.StartAsync(Ct);
        var pause = await _clock.Sleeping.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System, Ct);
        await job.StopAsync(Ct);

        Assert.Equal(DueDateNotices.Interval, pause);
        Assert.Equal(TimeSpan.FromMinutes(1), pause);
    }
}
