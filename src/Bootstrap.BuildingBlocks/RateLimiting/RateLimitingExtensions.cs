using System.Globalization;
using System.Threading.RateLimiting;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Options;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.RateLimiting;

/// <summary>A token bucket per caller (user id, or IP without a session) on every request but health, a sliding window on <see cref="Sensitive"/>, and a 429 problem with Retry-After.</summary>
public static class RateLimitingExtensions
{
    public const string Sensitive = "sensitive";

    public const string ProblemType = "urn:bootstrap:rate-limited";

    private static readonly string[] Unlimited = ["/health", "/alive"];

    public static void AddRateLimits(this IHostApplicationBuilder builder)
    {
        builder.Services.AddOptions<RateLimitingOptions>().BindConfiguration(RateLimitingOptions.Section)
            .ValidateWith(new RateLimitingOptionsValidator()).ValidateOnStart();
        builder.Services.AddRateLimiter(_ => { });
        builder.Services.AddSingleton<IConfigureOptions<RateLimiterOptions>, ConfigureRateLimits>();
    }

    /// <summary>Signing in and administration: the sliding window on top of the token bucket every request spends.</summary>
    public static TBuilder RequireSensitiveRateLimit<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireRateLimiting(Sensitive);

    /// <summary>The partition of a caller: its user id when it has a session, its IP address when it does not.</summary>
    internal static string CallerOf(HttpContext context) =>
        context.User.FindFirst(UserClaims.Id)?.Value is { Length: > 0 } user
            ? "user:" + user
            : "ip:" + (context.Connection.RemoteIpAddress?.ToString() ?? "unknown");

    internal static bool IsUnlimited(PathString path) =>
        Unlimited.Any(probe => path.StartsWithSegments(probe, StringComparison.Ordinal));

    private sealed class ConfigureRateLimits(IOptions<RateLimitingOptions> limits) : IConfigureOptions<RateLimiterOptions>
    {
        public void Configure(RateLimiterOptions options)
        {
            var values = limits.Value;
            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context => IsUnlimited(context.Request.Path)
                ? RateLimitPartition.GetNoLimiter(string.Empty)
                : RateLimitPartition.GetTokenBucketLimiter(CallerOf(context), _ => new TokenBucketRateLimiterOptions
                {
                    TokenLimit = values.TokenLimit,
                    TokensPerPeriod = values.TokensPerPeriod,
                    ReplenishmentPeriod = values.ReplenishmentPeriod,
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));
            options.AddPolicy(Sensitive, context => RateLimitPartition.GetSlidingWindowLimiter(CallerOf(context), _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = values.SensitivePermitLimit,
                Window = values.SensitiveWindow,
                SegmentsPerWindow = values.SensitiveSegments,
                QueueLimit = 0,
                AutoReplenishment = true,
            }));
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = (rejected, _) => RejectAsync(rejected);
        }
    }

    internal static async ValueTask RejectAsync(OnRejectedContext rejected)
    {
        var context = rejected.HttpContext;
        var seconds = rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter)
            ? Math.Max(1, (int)Math.Ceiling(retryAfter.TotalSeconds))
            : 1;
        context.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.Response.Headers.RetryAfter = seconds.ToString(CultureInfo.InvariantCulture);
        await context.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status429TooManyRequests,
                Title = $"Too many requests. Try again in {seconds} seconds.",
                Type = ProblemType,
            },
        });
    }
}
