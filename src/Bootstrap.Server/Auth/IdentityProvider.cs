using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using Polly;

namespace Bootstrap.Server.Auth;

internal static partial class IdentityProvider
{
    public static async Task<bool> ChallengeAsync(HttpContext context, AuthenticationProperties properties)
    {
        try
        {
            await context.ChallengeAsync(Bff.Oidc, properties);
            return true;
        }
        catch (Exception exception) when (Unreachable(exception))
        {
            LogUnavailable(context.RequestServices.GetRequiredService<ILogger<Bff.BffLog>>(), exception);
            return false;
        }
    }

    public static async Task EndSessionAsync(HttpContext context, string refreshToken, CancellationToken ct)
    {
        var oidc = context.RequestServices.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>().Get(Bff.Oidc);
        var logger = context.RequestServices.GetRequiredService<ILogger<Bff.BffLog>>();
        try
        {
            var configuration = oidc.Configuration
                ?? await (oidc.ConfigurationManager ?? throw new InvalidOperationException("OpenID Connect has no configuration manager.")).GetConfigurationAsync(ct);
            using var request = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["client_id"] = oidc.ClientId ?? string.Empty,
                ["client_secret"] = oidc.ClientSecret ?? string.Empty,
                ["refresh_token"] = refreshToken,
            });
            using var response = await oidc.Backchannel.PostAsync(new Uri(configuration.EndSessionEndpoint), request, ct);
            if (!response.IsSuccessStatusCode)
                LogEndSessionRefused(logger, (int)response.StatusCode);
        }
        catch (Exception exception) when (Unreachable(exception))
        {
            LogUnavailable(logger, exception);
        }
    }

    private static bool Unreachable(Exception exception) =>
        exception is InvalidOperationException or HttpRequestException or ExecutionRejectedException or OperationCanceledException;

    [LoggerMessage(Level = LogLevel.Warning, Message = "Keycloak refused to end the session ({Status}); the session here is gone")]
    private static partial void LogEndSessionRefused(ILogger logger, int status);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The identity provider does not answer; signing in and out of it is not possible")]
    private static partial void LogUnavailable(ILogger logger, Exception exception);
}
