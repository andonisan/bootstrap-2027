using System.Security.Claims;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bootstrap.Server.Auth;

/// <summary>The session's endpoints, on the same origin as the web: the web navigates to login and logout, and reads the user.</summary>
internal static class BffEndpoints
{
    public static void MapBff(this IEndpointRouteBuilder endpoints)
    {
        var auth = endpoints.MapGroup("/auth").WithTags("Session").AllowAnonymous();
        auth.MapGet("/login", LoginAsync)
            .WithName("SignIn").WithSummary("Starts signing in with Keycloak, and comes back to returnUrl, a path of this site.")
            .RequireSensitiveRateLimit();
        auth.MapPost("/logout", LogoutAsync)
            .WithName("SignOut").WithSummary("Ends the session here and in Keycloak, then goes back to the start page.");
        auth.MapGet("/user", CurrentUser)
            .WithName("GetSessionUser").WithSummary("The signed-in user's name and permissions; 401 without a session.")
            .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    /// <summary>Who is signed in, for the web: the name to show and what the roles allow. No token, no id.</summary>
    internal sealed record SessionUser(string Name, IReadOnlyList<string> Permissions);

    internal static Results<Ok<SessionUser>, UnauthorizedHttpResult> CurrentUser(ClaimsPrincipal user, PermissionCatalog permissions) =>
        user.Identity?.IsAuthenticated == true
            ? TypedResults.Ok(new SessionUser(user.FindFirstValue(UserClaims.Name) ?? user.FindFirstValue(UserClaims.UserName) ?? string.Empty, permissions.Of(user)))
            : TypedResults.Unauthorized();

    internal static async Task<Results<EmptyHttpResult, ProblemHttpResult>> LoginAsync(string? returnUrl, HttpContext context)
    {
        if (await IdentityProvider.ChallengeAsync(context, new AuthenticationProperties { RedirectUri = LocalPathOrRoot(returnUrl) }))
            return TypedResults.Empty;
        context.Response.Clear();
        context.Response.Headers.RetryAfter = "30";
        return TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, type: Bff.UnavailableProblemType,
            title: "Signing in is not possible right now: the identity provider does not answer. Try again in a moment.");
    }

    /// <summary>Revokes the session here, then ends it in Keycloak from the server: no token reaches the browser, not even an id token hint.</summary>
    internal static async Task<RedirectHttpResult> LogoutAsync(HttpContext context, CancellationToken ct)
    {
        var session = await context.AuthenticateAsync(Bff.Cookie);
        await context.SignOutAsync(Bff.Cookie);
        if (session.Properties?.GetTokenValue("refresh_token") is { Length: > 0 } refreshToken)
            await IdentityProvider.EndSessionAsync(context, refreshToken, ct);
        return TypedResults.LocalRedirect("/");
    }

    /// <summary>A path of this site, or <c>/</c>: never another site (an open redirect) nor a scheme-relative URL.</summary>
    internal static string LocalPathOrRoot(string? returnUrl) =>
        returnUrl is ['/', not ('/' or '\\'), ..] or "/" && Uri.IsWellFormedUriString(returnUrl, UriKind.Relative) ? returnUrl : "/";
}
