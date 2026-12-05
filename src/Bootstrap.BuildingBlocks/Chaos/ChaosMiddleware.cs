using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Bootstrap.BuildingBlocks.Chaos;

internal sealed partial class ChaosMiddleware(RequestDelegate next, ChaosSwitch chaos, TimeProvider clock, ILogger<ChaosMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var state = chaos.State;
        if (state.Fault == ChaosFault.None || !context.Request.Path.StartsWithSegments("/api", StringComparison.Ordinal))
        {
            await next(context);
            return;
        }

        Activity.Current?
            .SetTag("chaos.fault", state.Fault.ToString())
            .AddEvent(new ActivityEvent("chaos.injected"));
        LogInjected(logger, state.Fault, state.DelayMilliseconds, context.Request.Path);

        if (state.Fault == ChaosFault.Errors)
            throw new ChaosException();

        await Task.Delay(TimeSpan.FromMilliseconds(state.DelayMilliseconds), clock, context.RequestAborted);
        await next(context);
    }

    [LoggerMessage(EventId = 9000, Level = LogLevel.Warning, Message = "Chaos fault injected: {Fault} ({DelayMilliseconds} ms) on {Path}")]
    private static partial void LogInjected(ILogger logger, ChaosFault fault, int delayMilliseconds, PathString path);
}
