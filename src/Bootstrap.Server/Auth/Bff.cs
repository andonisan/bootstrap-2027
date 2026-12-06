using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Options;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Bootstrap.Server.Auth;

internal static partial class Bff
{
    public const string Cookie = CookieAuthenticationDefaults.AuthenticationScheme;
    public const string Oidc = OpenIdConnectDefaults.AuthenticationScheme;
    public const string CookieName = "__Host-bootstrap";
    public const string UnavailableProblemType = "urn:bootstrap:identity-provider-unavailable";
    public const string SignInFailedProblemType = "urn:bootstrap:sign-in-failed";

    private const string Backchannel = "KeycloakBackchannel";

    public static void AddBff(this WebApplicationBuilder builder)
    {
        builder.Services.AddOptions<BffOptions>().BindConfiguration(BffOptions.Section)
            .ValidateWith(new BffOptionsValidator(builder.Environment.IsDevelopment())).ValidateOnStart();
        var settings = builder.Configuration.GetSection(BffOptions.Section).Get<BffOptions>() ?? new BffOptions();

        builder.Services.AddDistributedMemoryCache();
        builder.Services.AddSingleton<ServerSessions>();
        builder.Services.AddSingleton<IPostConfigureOptions<CookieAuthenticationOptions>, UseServerSessions>();

        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultScheme = Cookie;
                options.DefaultChallengeScheme = Cookie;
                options.DefaultForbidScheme = Cookie;
            })
            .AddCookie(Cookie, ConfigureCookie)
            .AddKeycloakOpenIdConnect(settings.ServiceName, settings.Realm, Oidc, ConfigureOidc);
        builder.Services.AddSingleton<IConfigureOptions<CookieAuthenticationOptions>, BffSchemes>();
        builder.Services.AddSingleton<IConfigureOptions<OpenIdConnectOptions>, BffSchemes>();

        builder.Services.Configure<HttpStandardResilienceOptions>($"{Backchannel}-standard", resilience =>
        {
            resilience.Retry.DisableForUnsafeHttpMethods();
            resilience.Retry.MaxRetryAttempts = 1;
            resilience.AttemptTimeout.Timeout = TimeSpan.FromSeconds(3);
            resilience.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(7);
            resilience.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(10);
        });
    }

    private static void ConfigureCookie(CookieAuthenticationOptions options)
    {
        options.Cookie.Name = CookieName;
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.SameSite = SameSiteMode.Strict;
        options.Cookie.Path = "/";
        options.SlidingExpiration = true;
        options.Events.OnRedirectToLogin = context => Answer(context.Response, StatusCodes.Status401Unauthorized);
        options.Events.OnRedirectToAccessDenied = context => Answer(context.Response, StatusCodes.Status403Forbidden);
    }

    private static void ConfigureOidc(OpenIdConnectOptions options)
    {
        options.ResponseType = OpenIdConnectResponseType.Code;
        options.ResponseMode = OpenIdConnectResponseMode.Query;
        options.UsePkce = true;
        options.SaveTokens = true;
        options.MapInboundClaims = false;
        options.GetClaimsFromUserInfoEndpoint = false;
        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.SignInScheme = Cookie;
        options.SignOutScheme = Cookie;
        options.SignedOutRedirectUri = "/";
        options.TokenValidationParameters.NameClaimType = UserClaims.Name;
        options.TokenValidationParameters.RoleClaimType = UserClaims.Role;
        options.CorrelationCookie.SameSite = SameSiteMode.Lax;
        options.CorrelationCookie.SecurePolicy = CookieSecurePolicy.Always;
        options.NonceCookie.SameSite = SameSiteMode.Lax;
        options.NonceCookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Events.OnRemoteFailure = SignInFailedAsync;
    }

    private static Task Answer(HttpResponse response, int status)
    {
        response.StatusCode = status;
        return Task.CompletedTask;
    }

    private static async Task SignInFailedAsync(RemoteFailureContext context)
    {
        LogSignInFailed(context.HttpContext.RequestServices.GetRequiredService<ILogger<BffLog>>(), context.Failure);
        context.Response.StatusCode = StatusCodes.Status502BadGateway;
        await context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
        {
            HttpContext = context.HttpContext,
            ProblemDetails = new ProblemDetails
            {
                Status = StatusCodes.Status502BadGateway,
                Type = SignInFailedProblemType,
                Title = "Signing in did not finish. Go back to the start page to try again.",
            },
        });
        context.HandleResponse();
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Signing in failed at the callback")]
    private static partial void LogSignInFailed(ILogger logger, Exception? exception);

    internal sealed class BffLog;
}

internal sealed class BffSchemes(IOptions<BffOptions> bff, IHostEnvironment environment)
    : IConfigureNamedOptions<CookieAuthenticationOptions>, IConfigureNamedOptions<OpenIdConnectOptions>
{
    public void Configure(string? name, CookieAuthenticationOptions options)
    {
        if (string.Equals(name, Bff.Cookie, StringComparison.Ordinal))
            options.ExpireTimeSpan = bff.Value.SessionIdleTimeout;
    }

    public void Configure(string? name, OpenIdConnectOptions options)
    {
        if (!string.Equals(name, Bff.Oidc, StringComparison.Ordinal))
            return;
        options.ClientId = bff.Value.ClientId;
        options.ClientSecret = bff.Value.ClientSecret;
        if (!string.IsNullOrEmpty(bff.Value.Authority))
            options.Authority = bff.Value.Authority;
        options.RequireHttpsMetadata = !environment.IsDevelopment();
    }

    public void Configure(CookieAuthenticationOptions options) => Configure(Options.DefaultName, options);

    public void Configure(OpenIdConnectOptions options) => Configure(Options.DefaultName, options);
}
