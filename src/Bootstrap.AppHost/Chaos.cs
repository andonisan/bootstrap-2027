using System.Diagnostics;
using System.Net.Http.Json;
using Aspire.Hosting.ApplicationModel;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.AppHost;

/// <summary>
/// Dashboard commands that break things on purpose under `aspire start` (never in publish mode). The cases they drive
/// are in docs/chaos.md. Each method does nothing when the resource already has its commands.
/// </summary>
public static class Chaos
{
    public const string PauseCommand = "chaos-pause";
    public const string ResumeCommand = "chaos-resume";
    public const string LatencyCommand = "chaos-api-latency";
    public const string ErrorsCommand = "chaos-api-errors";
    public const string OffCommand = "chaos-api-off";
    public const string MillisecondsArgument = "milliseconds";

    /// <summary>Pause and resume the container: it keeps its data, but stops answering, like a hung server.</summary>
    public static IResourceBuilder<T> WithChaosPauseCommands<T>(this IResourceBuilder<T> container)
        where T : ContainerResource
    {
        if (!container.ApplicationBuilder.ExecutionContext.IsRunMode || HasCommand(container.Resource, PauseCommand))
            return container;

        var name = container.Resource.Name;
        return container
            .WithCommand(PauseCommand, $"Chaos: pause {name}", context => ContainerCliAsync(context, "pause"), new CommandOptions
            {
                Description = $"Freezes the {name} container (`pause`). It keeps its data but stops answering until you resume it.",
                ConfirmationMessage = $"Pause {name}? Resume it before you stop the AppHost.",
                IconName = "Pause",
                UpdateState = WhenRunning,
            })
            .WithCommand(ResumeCommand, $"Chaos: resume {name}", context => ContainerCliAsync(context, "unpause"), new CommandOptions
            {
                Description = $"Unfreezes the {name} container (`unpause`) after the pause command.",
                IconName = "Play",
                UpdateState = WhenRunning,
            });
    }

    /// <summary>Switch the API's fault injection (Bootstrap.BuildingBlocks.Chaos), which only exists in Development.</summary>
    public static IResourceBuilder<T> WithChaosFaultCommands<T>(this IResourceBuilder<T> api)
        where T : IResourceWithEndpoints, IResourceWithEnvironment
    {
        if (!api.ApplicationBuilder.ExecutionContext.IsRunMode || HasCommand(api.Resource, LatencyCommand))
            return api;

        return api
            .WithEnvironment("Chaos__Enabled", "true")
            .WithHttpCommand("/_chaos/latency", "Chaos: slow down the API", endpointName: "http", commandName: LatencyCommand, commandOptions: new HttpCommandOptions
            {
                Description = "Every /api request waits this long before it runs. Longer than the request timeout (10 s) is a hang, answered with a 503.",
                Method = HttpMethod.Post,
                IconName = "Clock",
                Arguments = [new InteractionInput { Name = MillisecondsArgument, Label = "Milliseconds", InputType = InputType.Number, Required = true, Value = "2000" }],
                PrepareRequest = context =>
                {
                    context.Request.Content = JsonContent.Create(new { milliseconds = context.Arguments.GetInt32(MillisecondsArgument) });
                    return Task.CompletedTask;
                },
            })
            .WithHttpCommand("/_chaos/errors", "Chaos: make the API fail", endpointName: "http", commandName: ErrorsCommand, commandOptions: new HttpCommandOptions
            {
                Description = "Every /api request throws. The API answers 500 ProblemDetails without a stack trace; /health stays up.",
                Method = HttpMethod.Post,
                IconName = "ErrorCircle",
            })
            .WithHttpCommand("/_chaos/off", "Chaos: stop the API faults", endpointName: "http", commandName: OffCommand, commandOptions: new HttpCommandOptions
            {
                Description = "Turns the latency and the errors off.",
                Method = HttpMethod.Post,
                IconName = "CheckmarkCircle",
            });
    }

    private static bool HasCommand(IResource resource, string name) =>
        resource.Annotations.OfType<ResourceCommandAnnotation>().Any(command => command.Name == name);

    private static ResourceCommandState WhenRunning(UpdateCommandStateContext context) =>
        context.ResourceSnapshot.State?.Text == KnownResourceStates.Running ? ResourceCommandState.Enabled : ResourceCommandState.Disabled;

    private static async Task<ExecuteCommandResult> ContainerCliAsync(ExecuteCommandContext context, string verb)
    {
        var notifications = context.Services.GetRequiredService<ResourceNotificationService>();
        var id = notifications.TryGetCurrentState(context.ResourceName, out var current)
            ? current.Snapshot.Properties.FirstOrDefault(property => property.Name == "container.id")?.Value as string
            : null;
        if (id is null)
            return CommandResults.Failure($"{context.ResourceName} has no container yet.");

        var runtime = context.Services.GetRequiredService<IConfiguration>()["ASPIRE_CONTAINER_RUNTIME"] ?? "docker";
        using var cli = Process.Start(new ProcessStartInfo(runtime, [verb, id]) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true })
            ?? throw new InvalidOperationException($"{runtime} did not start");
        var errors = cli.StandardError.ReadToEndAsync(context.CancellationToken);
        await cli.StandardOutput.ReadToEndAsync(context.CancellationToken);
        await cli.WaitForExitAsync(context.CancellationToken);
        return cli.ExitCode == 0
            ? CommandResults.Success($"{runtime} {verb} {context.ResourceName}")
            : CommandResults.Failure($"{runtime} {verb} failed: {await errors}");
    }
}
