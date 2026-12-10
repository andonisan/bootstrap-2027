using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Diagnostics.Metrics;
using System.Reflection;
using Bootstrap.BuildingBlocks.Results;
using Microsoft.Extensions.Logging;

namespace Bootstrap.BuildingBlocks.UseCases;

public sealed partial class UseCaseTelemetry
{
    public const string MeterName = "Bootstrap.BuildingBlocks";
    public const string Duration = "bootstrap.use_case.duration";
    public const string UseCaseLabel = "use_case";
    public const string OutcomeLabel = "outcome";
    public const string Ok = "ok";

    private static readonly ConcurrentDictionary<Assembly, ActivitySource> Sources = new();

    private readonly Histogram<double> _duration;
    private readonly TimeProvider _clock;
    private readonly ILogger<UseCaseTelemetry> _logger;

    public UseCaseTelemetry(IMeterFactory meters, TimeProvider clock, ILogger<UseCaseTelemetry> logger)
    {
        _clock = clock;
        _logger = logger;
        _duration = meters.Create(MeterName).CreateHistogram<double>(Duration, "s", "How long a use case took, by use case and outcome");
    }

    [SuppressMessage("Design", "BOOT006", Justification = "The use case label is the name in its [UseCase] attribute, and the outcome is Ok, exception or a Label of the error; UseCaseTests pins both.")]
    public async Task<Result<TValue>> RunAsync<TRequest, TValue>(TRequest request, Func<Task<Result<TValue>>> handle)
        where TRequest : notnull
    {
        var name = Describe<TRequest>.Name;
        using var span = Sources.GetOrAdd(typeof(TRequest).Assembly, assembly => new ActivitySource(assembly.GetName().Name ?? MeterName)).StartActivity(name);
        if (span is not null)
        {
            foreach (var (tag, read) in Describe<TRequest>.Tags)
                span.SetTag(tag, read(request)?.ToString());
        }
        var started = _clock.GetTimestamp();
        var outcome = "exception";
        try
        {
            var result = await handle();
            outcome = Outcome(result, name, span);
            return result;
        }
        finally
        {
            _duration.Record(_clock.GetElapsedTime(started).TotalSeconds,
                new KeyValuePair<string, object?>(UseCaseLabel, name), new KeyValuePair<string, object?>(OutcomeLabel, outcome));
        }
    }

    private string Outcome<TValue>(Result<TValue> result, string name, Activity? span)
    {
        if (result is not Error error)
            return Ok;
        span?.SetStatus(ActivityStatusCode.Error, error.Code);
        span?.SetTag("error.type", error.Code);
        LogFailed(_logger, name, error.Code);
        return Label(error);
    }

    private static string Label(Error error) => error switch
    {
        Error.NotFound => "not_found",
        Error.Conflict => "conflict",
        Error.Validation => "validation",
        Error.Rule => "rule",
    };

    public static string NameOf(Type request) =>
        request.DeclaringType?.GetCustomAttribute<UseCaseAttribute>()?.Name
        ?? throw new InvalidOperationException($"{request.FullName} is not nested in a use case with [UseCase(\"<module>.<entity>.<action>\")]");

    private static class Describe<TRequest>
    {
        public static readonly string Name = NameOf(typeof(TRequest));

        public static readonly (string Tag, Func<TRequest, object?> Read)[] Tags = TagsOf();

        private static (string Tag, Func<TRequest, object?> Read)[] TagsOf()
        {
            var tags = new List<(string, Func<TRequest, object?>)>();
            foreach (var property in typeof(TRequest).GetProperties())
            {
                if (property.GetCustomAttribute<SpanTagAttribute>() is { } tag)
                    tags.Add((tag.Name, request => property.GetValue(request)));
            }
            return [.. tags];
        }
    }

    [LoggerMessage(EventId = 2, EventName = "UseCaseFailed", Level = LogLevel.Information, Message = "Use case {UseCase} ended in {Error}")]
    private static partial void LogFailed(ILogger logger, string useCase, string error);
}
