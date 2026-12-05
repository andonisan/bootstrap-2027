using System.Diagnostics;
using OpenTelemetry;

namespace Bootstrap.BuildingBlocks.Messaging;

/// <summary>
/// The outbox's spans. A poll runs with instrumentation suppressed, so an idle outbox emits nothing; each message
/// it publishes gets a <c>process {EventType}</c> span (OpenTelemetry messaging conventions) whose parent is the
/// trace context stored with the message, so one trace runs from the request that raised the event to its handlers.
/// </summary>
internal static class MessagingTelemetry
{
    // Named after the assembly, like the domain rules' meter: the service defaults listen to every "Bootstrap.*" source.
    public const string Name = "Bootstrap.BuildingBlocks";

    public const string System = "bootstrap.outbox";
    public const string AttemptTag = "bootstrap.outbox.attempt";

    public static readonly ActivitySource Source = new(Name);

    /// <summary>Runs <paramref name="work"/> without emitting spans: a poll is housekeeping, not work.</summary>
    public static async Task<T> UnobservedAsync<T>(Func<Task<T>> work)
    {
        using var suppressed = SuppressInstrumentationScope.Begin();
        return await work();
    }

    public static Activity? StartProcess(OutboxMessage message)
    {
        // A message without a readable context (stored before the column existed) starts a trace of its own.
        var creation = ActivityContext.TryParse(message.TraceParent, message.TraceState, isRemote: true, out var stored) ? stored : default;
        var activity = Source.StartActivity($"process {ShortName(message.Type)}", ActivityKind.Consumer, creation);
        activity?.SetTag("messaging.system", System)
            .SetTag("messaging.operation.type", "process")
            .SetTag("messaging.operation.name", "process")
            .SetTag("messaging.destination.name", message.Type)
            .SetTag("messaging.message.id", message.Id.ToString())
            .SetTag(AttemptTag, message.Attempts + 1);
        return activity;
    }

    public static void Failed(Activity? activity, Exception error)
    {
        activity?.SetStatus(ActivityStatusCode.Error, error.Message)
            .SetTag("error.type", error.GetType().FullName)
            .AddException(error);
    }

    /// <summary>The event type without its namespace: <c>Bootstrap.Modules.Todos.Contracts.TodoItemCompleted</c> is <c>TodoItemCompleted</c>.</summary>
    public static string ShortName(string type) => type[(type.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
}
