using System.Diagnostics;
using Microsoft.AspNetCore.Http.Features;
using Bootstrap.BuildingBlocks.Authorization;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.HttpLogging;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;

namespace Bootstrap.Server.Auth;

/// <summary>CSRF, no-store, the user's opaque id in telemetry, and an HTTP log without credentials.</summary>
internal static partial class RequestGuards
{
    public const string CrossSiteProblemType = "urn:bootstrap:cross-site-request";

    /// <summary>The tag and the log scope key of the signed-in user: Keycloak's <c>sub</c>, an opaque id, never a name or a mail.</summary>
    public const string UserIdTag = "user.id";

    public static void AddHttpLogs(this IServiceCollection services) =>
        services.AddHttpLogging(logging =>
        {
            logging.LoggingFields = HttpLoggingFields.RequestMethod | HttpLoggingFields.RequestPath | HttpLoggingFields.RequestHeaders
                | HttpLoggingFields.ResponseStatusCode | HttpLoggingFields.Duration;
            logging.CombineLogs = true;
            // Only allow-listed headers are written; the rest appear as [Redacted]. These must never be on the list.
            logging.RequestHeaders.Remove(HeaderNames.Cookie);
            logging.RequestHeaders.Remove(HeaderNames.Authorization);
            logging.ResponseHeaders.Remove(HeaderNames.SetCookie);
            logging.RequestHeaders.Add("Sec-Fetch-Site");
        });

    /// <summary>A cross-site request that changes state is a 403, decided by <see cref="ICsrfProtection"/> (Fetch Metadata, then Origin).</summary>
    public static IApplicationBuilder UseCrossSiteRequestCheck(this IApplicationBuilder app) => app.Use(RefuseCrossSiteAsync);

    /// <summary>Every answer of the API, the session's included, is <c>Cache-Control: no-store</c> unless it says otherwise.</summary>
    public static IApplicationBuilder UseNoStore(this IApplicationBuilder app) => app.Use(NoStoreAsync);

    /// <summary>After authentication: the user's id on the request span and in the log scope of everything the request logs.</summary>
    public static IApplicationBuilder UseUserTelemetry(this IApplicationBuilder app) => app.Use(TagUserAsync);

    internal static async Task RefuseCrossSiteAsync(HttpContext context, RequestDelegate next)
    {
        var verdict = await context.RequestServices.GetRequiredService<ICsrfProtection>().ValidateAsync(context);
        if (verdict.IsAllowed)
        {
            await next(context);
            return;
        }
        LogCrossSite(context.RequestServices.GetRequiredService<ILogger<CrossSiteLog>>(), context.Request.Method, context.Request.Path);
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status403Forbidden,
                Type = CrossSiteProblemType,
                Title = "A request from another site cannot change anything here.",
            },
        });
    }

    internal static Task NoStoreAsync(HttpContext context, RequestDelegate next)
    {
        context.Response.OnStarting(() =>
        {
            if (!context.Response.Headers.ContainsKey(HeaderNames.CacheControl))
                context.Response.Headers.CacheControl = "no-store";
            return Task.CompletedTask;
        });
        return next(context);
    }

    internal static async Task TagUserAsync(HttpContext context, RequestDelegate next)
    {
        if (context.User.FindFirst(UserClaims.Id)?.Value is not { Length: > 0 } userId)
        {
            await next(context);
            return;
        }
        (context.Features.Get<IHttpActivityFeature>()?.Activity ?? Activity.Current)?.SetTag(UserIdTag, userId);
        var logger = context.RequestServices.GetRequiredService<ILogger<CrossSiteLog>>();
        using (logger.BeginScope(new Dictionary<string, object>(StringComparer.Ordinal) { [UserIdTag] = userId }))
            await next(context);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Refused a cross-site {Method} {Path}")]
    private static partial void LogCrossSite(ILogger logger, string method, PathString path);

    internal sealed class CrossSiteLog;
}
