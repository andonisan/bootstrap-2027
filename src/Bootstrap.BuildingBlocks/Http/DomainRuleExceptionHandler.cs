using System.Diagnostics.Metrics;
using Bootstrap.BuildingBlocks.Domain;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Bootstrap.BuildingBlocks.Http;

public sealed partial class DomainRuleExceptionHandler : IExceptionHandler
{
    public const string MeterName = "Bootstrap.BuildingBlocks";

    private readonly IProblemDetailsService _problems;
    private readonly ILogger<DomainRuleExceptionHandler> _logger;

    // The rule tag takes the rule ids written in the domain code, a bounded set; never a value a user typed.
    private readonly Counter<long> _broken;

    public DomainRuleExceptionHandler(IProblemDetailsService problems, IMeterFactory meters, ILogger<DomainRuleExceptionHandler> logger)
    {
        _problems = problems;
        _logger = logger;
        _broken = meters.Create(MeterName).CreateCounter<long>("bootstrap.domain_rules.broken", "{rule}", "Requests refused by a domain rule, by rule");
    }

    public async ValueTask<bool> TryHandleAsync(HttpContext httpContext, Exception exception, CancellationToken cancellationToken)
    {
        if (exception is not DomainRuleException rule)
            return false;

        _broken.Add(1, new KeyValuePair<string, object?>("rule", rule.Rule));
        LogBroken(_logger, rule.Rule);

        httpContext.Response.StatusCode = StatusCodes.Status422UnprocessableEntity;
        return await _problems.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            Exception = exception,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = rule.Message,
                Type = $"urn:bootstrap:rule:{rule.Rule}",
            },
        });
    }

    [LoggerMessage(EventId = 1, EventName = "DomainRuleBroken", Level = LogLevel.Warning, Message = "Domain rule {Rule} refused the request")]
    private static partial void LogBroken(ILogger logger, string rule);
}
