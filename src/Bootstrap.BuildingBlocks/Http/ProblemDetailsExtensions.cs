using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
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
        services.AddSingleton<RuleTelemetry>();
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

internal sealed class TracedProblemDetails(RuleTelemetry rules) : IConfigureOptions<ProblemDetailsOptions>
{
    public void Configure(ProblemDetailsOptions options) => options.CustomizeProblemDetails += context =>
    {
        ProblemDetailsExtensions.AddTrace(context);
        if (context.ProblemDetails.Type is { } type && type.StartsWith(ResultHttp.RuleType, StringComparison.Ordinal))
            rules.Refused(type[ResultHttp.RuleType.Length..]);
    };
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

    [SuppressMessage("Design", "BOOT006", Justification = "The rule is the code of an Error.Rule, which ResultHttp writes into the problem type; every code is a constant of its module's errors class.")]
    public void Refused(string rule)
    {
        _broken.Add(1, new KeyValuePair<string, object?>("rule", rule));
        LogBroken(_logger, rule);
    }

    [LoggerMessage(EventId = 1, EventName = "DomainRuleBroken", Level = LogLevel.Warning, Message = "Domain rule {Rule} refused the request")]
    private static partial void LogBroken(ILogger logger, string rule);
}
