using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Server.Auth;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>
/// The session the server keeps for the web (docs/decisions/2026-12-06-sign-in-through-a-bff.md): who gets in, what a
/// refusal looks like, the cookie, signing out, and the guards every request goes through.
/// </summary>
public sealed class SessionTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private HttpClient Client(bool redirects = true) => api.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = redirects,
    });

    [Theory]
    [InlineData("GET", "/api/lists")]
    [InlineData("POST", "/api/lists")]
    [InlineData("GET", "/api/admin/flags")]
    [InlineData("GET", "/auth/user")]
    public async Task Without_a_session_the_answer_is_a_401_problem_and_never_a_redirect(string method, string path)
    {
        using var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = method == "POST" ? JsonContent.Create(new { name = "Nobody's" }) : null };

        var response = await Client(redirects: false).WithoutSession().SendAsync(request, Ct);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task With_a_session_whose_roles_lack_the_permission_the_answer_is_a_403_problem()
    {
        var response = await Client().SignedInAs(Roles.Member).GetAsync(new Uri("/api/admin/flags", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task An_admin_reads_the_flag_catalog_with_each_flag_and_its_state()
    {
        var catalog = await Client().SignedInAs(Roles.Admin).GetFromJsonAsync<JsonElement>("/api/admin/flags", Ct);

        var dueDates = Assert.Single(catalog.GetProperty("flags").EnumerateArray(), flag => flag.GetProperty("key").GetString() == "due-dates");
        Assert.True(dueDates.GetProperty("on").GetBoolean());
        Assert.Equal("Todos", dueDates.GetProperty("owner").GetString());
    }

    [Fact]
    public async Task A_role_the_server_does_not_know_grants_nothing()
    {
        var client = Client().SignedInAs("none");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(new Uri("/api/lists", UriKind.Relative), Ct)).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<BffEndpoints.SessionUser>("/auth/user", Ct))!.Permissions);
    }

    [Theory]
    [InlineData(Roles.Member, new[] { "todos.lists.read", "todos.lists.write" })]
    [InlineData(Roles.Admin, new[] { "flags.manage", "todos.lists.read", "todos.lists.write" })]
    public async Task The_session_user_has_a_name_and_the_permissions_its_roles_grant(string role, string[] permissions)
    {
        var user = await Client().SignedInAs(role).GetFromJsonAsync<BffEndpoints.SessionUser>("/auth/user", Ct);

        Assert.Equal($"Test {role}", user!.Name);
        Assert.Equal(permissions, user.Permissions);
    }

    [Fact]
    public async Task Signing_in_goes_to_keycloak_with_the_code_flow_and_pkce_and_no_token_in_the_url()
    {
        var response = await Client(redirects: false).WithoutSession().GetAsync(new Uri("/auth/login?returnUrl=/lists/42", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var location = response.Headers.Location!;
        Assert.StartsWith($"{TestSessions.Issuer}/protocol/openid-connect/auth?", location.ToString(), StringComparison.Ordinal);
        var query = System.Web.HttpUtility.ParseQueryString(location.Query);
        Assert.Equal("code", query["response_type"]);
        Assert.Equal("S256", query["code_challenge_method"]);
        Assert.False(string.IsNullOrEmpty(query["code_challenge"]));
        Assert.Equal("bootstrap-bff", query["client_id"]);
        Assert.Equal("https://localhost/signin-oidc", query["redirect_uri"]);
        Assert.Null(query["client_secret"]);
    }

    [Theory]
    [InlineData("/lists/42", "/lists/42")]
    [InlineData("/", "/")]
    [InlineData(null, "/")]
    [InlineData("", "/")]
    [InlineData("https://elsewhere.test/", "/")]
    [InlineData("//elsewhere.test/", "/")]
    [InlineData("/\\elsewhere.test/", "/")]
    [InlineData("lists/42", "/")]
    public void After_signing_in_the_person_goes_back_only_to_a_path_of_this_site(string? returnUrl, string expected) =>
        Assert.Equal(expected, BffEndpoints.LocalPathOrRoot(returnUrl));

    [Fact]
    public async Task The_session_cookie_is_host_only_http_only_secure_and_strict_and_holds_no_token()
    {
        var client = Client().WithoutSession();

        var signedIn = await client.PostAsync(new Uri($"/_test/session?role={Roles.Member}&user=cookie-1", UriKind.Relative), null, Ct);

        var cookie = Assert.Single(signedIn.Headers.GetValues("Set-Cookie"), header => header.StartsWith(Bff.CookieName + "=", StringComparison.Ordinal));
        var attributes = cookie.Split(';', StringSplitOptions.TrimEntries).Skip(1).Select(attribute => attribute.ToLowerInvariant()).ToArray();
        Assert.Contains("path=/", attributes);
        Assert.Contains("secure", attributes);
        Assert.Contains("httponly", attributes);
        Assert.Contains("samesite=strict", attributes);
        Assert.DoesNotContain(attributes, attribute => attribute.StartsWith("domain=", StringComparison.Ordinal));
        Assert.True(cookie.Length < 600, $"The cookie holds more than a session key: {cookie.Length} characters");
        Assert.DoesNotContain("eyJ", cookie, StringComparison.Ordinal);
        Assert.Equal("Test member", (await client.GetFromJsonAsync<BffEndpoints.SessionUser>("/auth/user", Ct))!.Name);
    }

    [Fact]
    public async Task Signing_out_revokes_the_session_on_the_server_so_the_old_cookie_no_longer_works()
    {
        var client = Client(redirects: false).WithoutSession();
        var signedIn = await client.PostAsync(new Uri($"/_test/session?role={Roles.Member}&user=revoked-1", UriKind.Relative), null, Ct);
        var cookie = signedIn.Headers.GetValues("Set-Cookie").Single(header => header.StartsWith(Bff.CookieName + "=", StringComparison.Ordinal)).Split(';')[0];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(new Uri("/api/lists", UriKind.Relative), Ct)).StatusCode);

        using var logout = new HttpRequestMessage(HttpMethod.Post, "/auth/logout");
        logout.Headers.Add("Sec-Fetch-Site", "same-origin");
        var signedOut = await client.SendAsync(logout, Ct);

        Assert.Equal(HttpStatusCode.Redirect, signedOut.StatusCode);
        Assert.Equal("/", signedOut.Headers.Location?.ToString());
        using var replay = new HttpRequestMessage(HttpMethod.Get, "/api/lists");
        replay.Headers.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Client().WithoutSession().SendAsync(replay, Ct)).StatusCode);
    }

    [Theory]
    [InlineData("cross-site", HttpStatusCode.Forbidden)]
    [InlineData("same-origin", HttpStatusCode.Created)]
    [InlineData(null, HttpStatusCode.Created)]
    public async Task A_request_from_another_site_cannot_change_anything(string? fetchSite, HttpStatusCode expected)
    {
        var name = $"From {fetchSite ?? "a client that is not a browser"} {Guid.NewGuid():N}";
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/lists") { Content = JsonContent.Create(new { name }) };
        if (fetchSite is not null)
            request.Headers.Add("Sec-Fetch-Site", fetchSite);
        var client = Client().SignedInAs(Roles.Member);

        var response = await client.SendAsync(request, Ct);

        Assert.Equal(expected, response.StatusCode);
        var lists = await client.GetFromJsonAsync<JsonElement[]>("/api/lists", Ct);
        Assert.Equal(expected == HttpStatusCode.Created, lists!.Any(list => list.GetProperty("name").GetString() == name));
        if (expected == HttpStatusCode.Forbidden)
            Assert.Equal(RequestGuards.CrossSiteProblemType, (await response.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("type").GetString());
    }

    [Theory]
    [InlineData("/api/lists")]
    [InlineData("/auth/user")]
    [InlineData("/api/features")]
    public async Task No_answer_is_kept_by_a_cache(string path)
    {
        var response = await Client().SignedInAs(Roles.Member).GetAsync(new Uri(path, UriKind.Relative), Ct);

        Assert.True(response.Headers.CacheControl?.NoStore, $"{path}: Cache-Control is '{response.Headers.CacheControl}'");
    }
}
