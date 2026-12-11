using System.Diagnostics;
using System.Diagnostics.Metrics;
using Bootstrap.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Http;

public static class ProblemDetailsExtensions
{
    public const string TraceIdKey = "traceId";

    public static IServiceCollection AddTracedProblemDetails(this IServiceCollection services)
    {
        services.AddProblemDetails();
        services.AddSingleton<IConfigureOptions<ProblemDetailsOptions>, TracedProblemDetails>();
        return services;
    }

    internal static void AddTrace(ProblemDetailsContext context)
    {
        var request = context.HttpContext.Request;
        context.ProblemDetails.Instance ??= $"{request.PathBase}{request.Path}";
        context.ProblemDetails.Extensions[TraceIdKey] = Activity.Current?.TraceId.ToHexString() ?? context.HttpContext.TraceIdentifier;
    }
}

internal sealed class TracedProblemDetails : IConfigureOptions<ProblemDetailsOptions>
{
    public void Configure(ProblemDetailsOptions options) => options.CustomizeProblemDetails += ProblemDetailsExtensions.AddTrace;
}

public sealed partial class RuleTelemetry
{
    public const string MeterName = "Bootstrap.BuildingBlocks";

    private readonly ILogger<RuleTelemetry> _logger;

    private readonly Counter<long> _broken;

    public RuleTelemetry(IMeterFactory meters, ILogger<RuleTelemetry> logger)
    {
        _logger = logger;
        _broken = meters.Create(MeterName).CreateCounter<long>("bootstrap.domain_rules.broken", "{rule}", "Requests refused by a domain rule, by rule");
    }

    public void Refused(RuleCode rule)
    {
        _broken.Add(1, new KeyValuePair<string, object?>("rule", rule.Text));
        LogBroken(_logger, rule.Text);
    }

    [LoggerMessage(EventId = 1, EventName = "DomainRuleBroken", Level = LogLevel.Warning, Message = "Domain rule {Rule} refused the request")]
    private static partial void LogBroken(ILogger logger, string rule);
}
