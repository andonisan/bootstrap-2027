using System.Diagnostics;
using System.Text.Json;
using Aspire.Hosting.Pipelines;
using Microsoft.Extensions.Logging;

namespace Bootstrap.AppHost;

internal static class CiPipeline
{
    private const string Verify = "scripts/verify.mjs";

    private sealed record Step(string Id, string Name, string[] DependsOn, string Stage);

    public static void AddCiPipeline(this IDistributedApplicationBuilder builder)
    {
        if (!builder.ExecutionContext.IsPublishMode)
            return;

        var root = Path.GetFullPath(Path.Combine(builder.AppHostDirectory, "..", ".."));
        var steps = ListSteps(root);

        foreach (var step in steps)
            builder.Pipeline.AddStep(step.Id, context => RunStepAsync(root, step, context), dependsOn: step.DependsOn);

        builder.Pipeline.AddStep("commit-stage", _ => Task.CompletedTask, dependsOn: StageOf(steps, "commit"));
        builder.Pipeline.AddStep("acceptance-stage", _ => Task.CompletedTask, dependsOn: StageOf(steps, "acceptance"));
        builder.Pipeline.AddStep("ci", _ => Task.CompletedTask, dependsOn: steps.Select(step => step.Id).ToArray());
    }

    private static string[] StageOf(List<Step> steps, string stage) =>
        steps.Where(step => string.Equals(step.Stage, stage, StringComparison.Ordinal)).Select(step => step.Id).ToArray();

    private static List<Step> ListSteps(string root)
    {
        using var node = Process.Start(Node(root, "--list"))
            ?? throw new InvalidOperationException("node did not start");
        var json = node.StandardOutput.ReadToEnd();
        var errors = node.StandardError.ReadToEnd();
        node.WaitForExit();
        if (node.ExitCode != 0)
            throw new InvalidOperationException($"node {Verify} --list failed: {errors}");

        return JsonSerializer.Deserialize<List<Step>>(json, JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException($"node {Verify} --list printed no steps");
    }

    private static async Task RunStepAsync(string root, Step step, PipelineStepContext context)
    {
        using var node = Process.Start(Node(root, "--step", step.Id))
            ?? throw new InvalidOperationException("node did not start");

        var output = PumpAsync(node.StandardOutput, context.Logger, context.CancellationToken);
        var errors = PumpAsync(node.StandardError, context.Logger, context.CancellationToken);
        await node.WaitForExitAsync(context.CancellationToken);
        await Task.WhenAll(output, errors);

        if (node.ExitCode != 0)
            throw new InvalidOperationException($"{step.Name} failed: node {Verify} --step {step.Id} reproduces it");
    }

    private static async Task PumpAsync(StreamReader reader, ILogger logger, CancellationToken cancellationToken)
    {
        while (await reader.ReadLineAsync(cancellationToken) is { } line)
            logger.LogInformation("{Line}", line);
    }

    private static ProcessStartInfo Node(string root, params string[] arguments)
    {
        var info = new ProcessStartInfo("node")
        {
            WorkingDirectory = root,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add(Verify);
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);
        return info;
    }
}
