using System.Security.Claims;
using System.Text.Encodings.Web;
using Bootstrap.BuildingBlocks.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Bootstrap.Testing;

/// <summary>Test sessions: a request with <see cref="Header"/> (<c>member 42</c>) is that user; without it, the real cookie decides.</summary>
public static class TestSessions
{
    public const string Header = "X-Test-User";
    public const string Issuer = "https://identity.test/realms/bootstrap";
    private const string Scheme = "Test";
    private const string Selector = "TestOrCookie";

    public static IServiceCollection AddTestSessions(this IServiceCollection services)
    {
        services.AddAuthentication()
            .AddScheme<AuthenticationSchemeOptions, HeaderSessions>(Scheme, configureOptions: null)
            .AddPolicyScheme(Selector, displayName: null, options => options.ForwardDefaultSelector = context =>
                context.Request.Headers.ContainsKey(Header) ? Scheme : CookieAuthenticationDefaults.AuthenticationScheme);
        services.PostConfigure<AuthenticationOptions>(options => options.DefaultAuthenticateScheme = Selector);
        services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options => options.Configuration = new OpenIdConnectConfiguration
        {
            Issuer = Issuer,
            AuthorizationEndpoint = $"{Issuer}/protocol/openid-connect/auth",
            TokenEndpoint = $"{Issuer}/protocol/openid-connect/token",
            EndSessionEndpoint = $"{Issuer}/protocol/openid-connect/logout",
        });
        services.AddSingleton<IStartupFilter, SessionEndpoint>();
        return services;
    }

    /// <summary>Every request of this client is signed in with the role, as a user of its own unless one is given.</summary>
    public static HttpClient SignedInAs(this HttpClient client, string role, string? userId = null)
    {
        client.DefaultRequestHeaders.Remove(Header);
        client.DefaultRequestHeaders.Add(Header, $"{role} {userId ?? Guid.NewGuid().ToString("N")}");
        return client;
    }

    public static HttpClient WithoutSession(this HttpClient client)
    {
        client.DefaultRequestHeaders.Remove(Header);
        return client;
    }

    internal static ClaimsPrincipal User(string role, string userId, string authenticationType)
    {
        List<Claim> claims = [new(UserClaims.Id, userId), new(UserClaims.Name, $"Test {role}")];
        if (Roles.All.Contains(role))
            claims.Add(new Claim(UserClaims.Role, role));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, authenticationType, UserClaims.Name, UserClaims.Role));
    }

    private sealed class HeaderSessions(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync() =>
            Task.FromResult(Request.Headers[Header].ToString().Split(' ') is [var role, var userId]
                ? AuthenticateResult.Success(new AuthenticationTicket(User(role, userId, Scheme.Name), Scheme.Name))
                : AuthenticateResult.Fail($"{Header} is not '<role> <user id>'."));
    }

    private sealed class SessionEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Map("/_test/session", session => session.Run(context => context.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                User(context.Request.Query["role"].ToString(), context.Request.Query["user"].ToString(), "Keycloak"))));
            next(app);
        };
    }
}
