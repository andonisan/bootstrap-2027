using System.Net;
using System.Text.RegularExpressions;

namespace Bootstrap.ChaosTests;

/// <summary>
/// Signs in the way a browser does: the API's <c>/auth/login</c>, Keycloak's form with a test user of the development
/// realm (src/Bootstrap.AppHost/Realms/bootstrap.json), and the callback. Cookies are carried by hand, per host, since
/// the session cookie is Secure and these calls are plain http to localhost. Returns the session cookie's value.
/// </summary>
internal static partial class KeycloakSignIn
{
    public const string SessionCookie = "__Host-bootstrap";

    public static async Task<string> SessionAsync(Uri api, string user, CancellationToken ct)
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false };
        using var http = new HttpClient(handler);
        var jar = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);

        using var form = await FollowAsync(http, jar, new HttpRequestMessage(HttpMethod.Get, new Uri(api, "/auth/login?returnUrl=/")), ct);
        var action = FormAction().Match(await form.Content.ReadAsStringAsync(ct));
        Assert.True(action.Success, "Keycloak's sign-in page has no form.");
        using var credentials = new FormUrlEncodedContent(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["username"] = user,
            ["password"] = user, // The development realm's test users have their name as their password.
            ["credentialId"] = string.Empty,
        });
        var post = new HttpRequestMessage(HttpMethod.Post, new Uri(WebUtility.HtmlDecode(action.Groups[1].Value))) { Content = credentials };
        (await FollowAsync(http, jar, post, ct)).Dispose();

        return jar.GetValueOrDefault(api.Authority)?.GetValueOrDefault(SessionCookie)
            ?? throw new InvalidOperationException($"Signing in as {user} left no {SessionCookie} cookie.");
    }

    private static async Task<HttpResponseMessage> FollowAsync(
        HttpClient http, Dictionary<string, Dictionary<string, string>> jar, HttpRequestMessage request, CancellationToken ct)
    {
        for (var hop = 0; hop < 10; hop++)
        {
            var host = request.RequestUri!.Authority;
            if (jar.TryGetValue(host, out var cookies) && cookies.Count > 0)
                request.Headers.Add("Cookie", string.Join("; ", cookies.Select(cookie => $"{cookie.Key}={cookie.Value}")));
            var response = await http.SendAsync(request, ct);
            Keep(jar, host, response);
            if (response.Headers.Location is not { } next)
                return response;
            var from = request.RequestUri;
            request.Dispose();
            response.Dispose();
            request = new HttpRequestMessage(HttpMethod.Get, next.IsAbsoluteUri ? next : new Uri(from, next));
        }
        throw new InvalidOperationException("Signing in redirected more than ten times.");
    }

    private static void Keep(Dictionary<string, Dictionary<string, string>> jar, string host, HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Set-Cookie", out var setCookies))
            return;
        if (!jar.TryGetValue(host, out var cookies))
            jar[host] = cookies = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in setCookies.Select(header => header.Split(';', 2)[0].Split('=', 2)))
        {
            if (pair is [var name, var value] && value.Length > 0)
                cookies[name.Trim()] = value;
            else if (pair is [var gone, _])
                cookies.Remove(gone.Trim());
        }
    }

    [GeneratedRegex("<form[^>]*action=\"([^\"]+)\"", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex FormAction();
}
