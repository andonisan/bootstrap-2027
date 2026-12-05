using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.BuildingBlocks.Http;

/// <summary>
/// No request runs longer than <c>Http:RequestTimeoutSeconds</c> (10 by default). One that does is answered with a
/// 503 ProblemDetails and a Retry-After, instead of hanging while a dependency (SQL Server) does not answer.
/// </summary>
public static class RequestTimeoutExtensions
{
    public const string SecondsKey = "Http:RequestTimeoutSeconds";
    public const string ProblemType = "urn:bootstrap:timeout";
    private const int DefaultSeconds = 10;
    private const string RetryAfterSeconds = "5";

    public static void AddRequestTimeout(this IHostApplicationBuilder builder)
    {
        var timeout = TimeSpan.FromSeconds(builder.Configuration.GetValue(SecondsKey, DefaultSeconds));
        builder.Services.AddRequestTimeouts(options => options.DefaultPolicy = new RequestTimeoutPolicy
        {
            Timeout = timeout,
            TimeoutStatusCode = StatusCodes.Status503ServiceUnavailable,
            WriteTimeoutResponse = context => WriteTimeoutAsync(context, timeout),
        });
    }

    /// <summary>
    /// The timeout middleware, and inside it a step that turns any exception thrown after the timeout fired (SqlClient
    /// throws its own exception when a login is cut short) into the cancellation the timeout middleware answers.
    /// </summary>
    public static void UseRequestTimeout(this WebApplication app)
    {
        app.UseRequestTimeouts();
        app.Use(ReportAsTimeoutAsync);
    }

    internal static async Task ReportAsTimeoutAsync(HttpContext context, RequestDelegate next)
    {
        var timeout = context.Features.Get<IHttpRequestTimeoutFeature>()?.RequestTimeoutToken ?? CancellationToken.None;
        try
        {
            await next(context);
        }
        catch (Exception exception) when (exception is not OperationCanceledException && timeout.IsCancellationRequested)
        {
            throw new OperationCanceledException("The request timed out.", exception, timeout);
        }
    }

    internal static async Task WriteTimeoutAsync(HttpContext context, TimeSpan timeout)
    {
        context.Response.Headers.RetryAfter = RetryAfterSeconds;
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status503ServiceUnavailable,
                Title = $"The request did not finish within {timeout.TotalSeconds:0} seconds. Try again in a moment.",
                Type = ProblemType,
            },
        });
    }
}
