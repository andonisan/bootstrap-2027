using System.Diagnostics;
using Bootstrap.BuildingBlocks.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;

namespace Bootstrap.UnitTests.Messaging;

/// <summary>Records whether instrumentation was suppressed when the outbox read a row.</summary>
internal sealed class SuppressionProbe : IMaterializationInterceptor
{
    public List<bool> Reads { get; } = [];

    public object InitializedInstance(MaterializationInterceptionData materializationData, object entity)
    {
        lock (Reads)
            Reads.Add(Sdk.SuppressInstrumentation);
        return entity;
    }
}

/// <summary>Records the span it runs under and whether instrumentation was suppressed, and throws when told to.</summary>
internal sealed class TracedHandler : IIntegrationEventHandler<Ping>
{
    public List<(ActivitySpanId? Span, bool Suppressed)> Calls { get; } = [];

    public Exception? Failure { get; set; }

    public Task HandleAsync(Ping integrationEvent, CancellationToken cancellationToken)
    {
        Calls.Add((Activity.Current?.SpanId, Sdk.SuppressInstrumentation));
        return Failure is { } failure ? Task.FromException(failure) : Task.CompletedTask;
    }
}

public sealed class MessagingTelemetryTests : IClassFixture<TestDatabase>, IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly SuppressionProbe _probe = new();
    private readonly TracedHandler _handler = new();
    private readonly List<Activity> _spans = [];
    private readonly ActivityListener _listener;
    private readonly ServiceProvider _services;

    private readonly TestDatabase _database;

    public MessagingTelemetryTests(TestDatabase database)
    {
        _database = database;
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == MessagingTelemetry.Name,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (_spans)
                    _spans.Add(activity);
            },
        };
        ActivitySource.AddActivityListener(_listener);
        _services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton<TimeProvider>(new Clock(Now))
            .AddSingleton(_handler)
            .AddDbContext<MessagingDbContext>(options => options.UseSqlServer(_database.ConnectionString).AddInterceptors(_probe))
            .AddOutbox<MessagingDbContext>()
            .AddIntegrationEventHandler<Ping, TracedHandler>()
            .BuildServiceProvider();
    }

    public async ValueTask InitializeAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        await _database.ResetAsync(scope.ServiceProvider.GetRequiredService<MessagingDbContext>());
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static Activity W3CSpan(string? traceState = null)
    {
        var span = new Activity("request").SetIdFormat(ActivityIdFormat.W3C);
        span.ActivityTraceFlags = ActivityTraceFlags.Recorded;
        span.TraceStateString = traceState;
        return span.Start();
    }

    private static OutboxMessage NewMessage() => OutboxMessage.From(new Ping(Guid.CreateVersion7(Now), Now, "hello"));

    private async Task<OutboxMessage> EnqueueAsync(OutboxMessage message)
    {
        await using var scope = _services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
        db.Set<OutboxMessage>().Add(message);
        await db.SaveChangesAsync(Ct);
        return message;
    }

    private async Task<int> ProcessAsync()
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<OutboxProcessor<MessagingDbContext>>().ProcessBatchAsync(Ct);
    }

    private Activity SpanOf(OutboxMessage message)
    {
        lock (_spans)
            return Assert.Single(_spans, span => Equals(span.GetTagItem("messaging.message.id"), message.Id.ToString()));
    }

    [Fact]
    public void A_message_keeps_the_trace_context_of_the_span_that_raised_it()
    {
        using var request = W3CSpan("vendor=value");

        var message = NewMessage();

        Assert.Equal(request.Id, message.TraceParent);
        Assert.Equal("vendor=value", message.TraceState);
    }

    [Fact]
    public void A_message_raised_outside_a_span_has_no_trace_context()
    {
        var message = NewMessage();

        Assert.Null(message.TraceParent);
        Assert.Null(message.TraceState);
    }

    [Fact]
    public void A_hierarchical_span_is_not_stored_since_its_id_is_no_traceparent()
    {
        using var request = new Activity("legacy").SetIdFormat(ActivityIdFormat.Hierarchical).Start();

        Assert.Null(NewMessage().TraceParent);
    }

    [Fact]
    public void A_tracestate_longer_than_the_column_is_dropped_and_one_that_fits_is_kept()
    {
        var fits = $"v={new string('x', OutboxMessage.TraceStateMaxLength - 2)}";
        using (W3CSpan(fits))
            Assert.Equal(fits, NewMessage().TraceState);

        using var request = W3CSpan($"{fits}x");
        var message = NewMessage();

        Assert.Equal(request.Id, message.TraceParent);
        Assert.Null(message.TraceState);
    }

    [Fact]
    public async Task An_idle_poll_emits_no_span()
    {
        Assert.Equal(0, await ProcessAsync());

        lock (_spans)
            Assert.DoesNotContain(_spans, span => span.Source.Name == MessagingTelemetry.Name && span.GetTagItem("messaging.message.id") is null);
    }

    [Fact]
    public async Task The_poll_reads_unobserved_and_the_handler_runs_observed_under_the_process_span()
    {
        await EnqueueAsync(NewMessage());

        Assert.Equal(1, await ProcessAsync());

        Assert.NotEmpty(_probe.Reads);
        Assert.All(_probe.Reads, read => Assert.True(read));
        var (span, suppressed) = Assert.Single(_handler.Calls);
        Assert.False(suppressed);
        Assert.NotNull(span);
        Assert.False(Sdk.SuppressInstrumentation);
    }

    [Fact]
    public async Task A_message_is_processed_under_a_consumer_span_whose_parent_is_the_stored_context()
    {
        OutboxMessage message;
        ActivityContext request;
        using (var raised = W3CSpan("vendor=value"))
        {
            message = NewMessage();
            request = raised.Context;
        }
        await EnqueueAsync(message);

        await ProcessAsync();

        var span = SpanOf(message);
        Assert.Equal("process Ping", span.DisplayName);
        Assert.Equal(ActivityKind.Consumer, span.Kind);
        Assert.Equal(request.TraceId, span.TraceId);
        Assert.Equal(request.SpanId, span.ParentSpanId);
        Assert.True(span.HasRemoteParent);
        Assert.Equal("vendor=value", span.TraceStateString);
        Assert.Equal(span.SpanId, Assert.Single(_handler.Calls).Span);
        Assert.Equal("bootstrap.outbox", span.GetTagItem("messaging.system"));
        Assert.Equal("process", span.GetTagItem("messaging.operation.type"));
        Assert.Equal("process", span.GetTagItem("messaging.operation.name"));
        Assert.Equal(typeof(Ping).FullName, span.GetTagItem("messaging.destination.name"));
        Assert.Equal(1, span.GetTagItem(MessagingTelemetry.AttemptTag));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
    }

    [Fact]
    public async Task A_message_without_a_stored_context_starts_a_trace_of_its_own()
    {
        var message = await EnqueueAsync(NewMessage());

        await ProcessAsync();

        var span = SpanOf(message);
        Assert.Equal(default, span.ParentSpanId);
        Assert.False(span.HasRemoteParent);
    }

    [Fact]
    public async Task A_failed_attempt_marks_its_span_as_an_error_with_the_exception_and_counts_the_attempt()
    {
        _handler.Failure = new InvalidOperationException("The mail server is down.");
        var message = await EnqueueAsync(NewMessage());

        await ProcessAsync();

        var span = SpanOf(message);
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal("The mail server is down.", span.StatusDescription);
        Assert.Equal(typeof(InvalidOperationException).FullName, span.GetTagItem("error.type"));
        Assert.Contains(span.Events, e => e.Name == "exception");
    }

    [Fact]
    public async Task A_poison_message_marks_its_span_as_an_error()
    {
        var message = NewMessage();
        await EnqueueAsync(message);
        await using (var scope = _services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MessagingDbContext>();
            var stored = await db.Set<OutboxMessage>().SingleAsync(m => m.Id == message.Id, Ct);
            db.Entry(stored).Property(m => m.Payload).CurrentValue = "not json";
            await db.SaveChangesAsync(Ct);
        }

        await ProcessAsync();

        var span = SpanOf(message);
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal(typeof(PoisonMessageException).FullName, span.GetTagItem("error.type"));
    }

    [Fact]
    public async Task A_retry_counts_its_attempt_on_the_span()
    {
        var message = NewMessage();
        message.MarkFailed(new InvalidOperationException("down"), Now.AddMinutes(-10), new OutboxOptions());
        await EnqueueAsync(message);

        await ProcessAsync();

        Assert.Equal(2, SpanOf(message).GetTagItem(MessagingTelemetry.AttemptTag));
    }

    [Fact]
    public async Task Unobserved_work_is_suppressed_only_while_it_runs()
    {
        var inside = await MessagingTelemetry.UnobservedAsync(() => Task.FromResult(Sdk.SuppressInstrumentation));

        Assert.True(inside);
        Assert.False(Sdk.SuppressInstrumentation);
    }

    [Theory]
    [InlineData("Bootstrap.Modules.Todos.Contracts.Completion", "Completion")]
    [InlineData("Ping", "Ping")]
    public void The_span_names_the_event_without_its_namespace(string type, string expected) =>
        Assert.Equal(expected, MessagingTelemetry.ShortName(type));

    public async ValueTask DisposeAsync()
    {
        _listener.Dispose();
        await _services.DisposeAsync();
    }
}
