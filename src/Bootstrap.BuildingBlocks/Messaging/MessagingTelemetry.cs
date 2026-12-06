using System.Diagnostics;
using OpenTelemetry;

namespace Bootstrap.BuildingBlocks.Messaging;

internal static class MessagingTelemetry
{
    public const string Name = "Bootstrap.BuildingBlocks";

    public const string System = "bootstrap.outbox";
    public const string AttemptTag = "bootstrap.outbox.attempt";

    public static readonly ActivitySource Source = new(Name);

    public static async Task<T> UnobservedAsync<T>(Func<Task<T>> work)
    {
        using var suppressed = SuppressInstrumentationScope.Begin();
        return await work();
    }

    public static Activity? StartProcess(OutboxMessage message)
    {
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

    public static string ShortName(string type) => type[(type.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
}
