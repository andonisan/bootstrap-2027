using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.RateLimiting;
using Bootstrap.Testing;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>
/// The rate limits, per caller. Each test is a user of its own, so it has buckets and windows of its own: no test
/// spends another's, whatever runs at the same time. The administration endpoints allow 10 requests a minute. The
/// fixture raises the bucket to <see cref="ApiFixture.TokenLimit"/> so a test can fill a list; the bucket's own test spends it.
/// </summary>
public sealed class RateLimitTests(ApiFixture api)
{
    private const int SensitivePermitLimit = 10;
    private const string FlagCatalog = "/api/admin/flags";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Past_the_window_of_the_administration_endpoints_the_answer_is_a_429_problem_with_retry_after()
    {
        var admin = api.CreateClient().SignedInAs(Roles.Admin);
        for (var request = 0; request < SensitivePermitLimit; request++)
            Assert.Equal(HttpStatusCode.OK, (await admin.GetAsync(new Uri(FlagCatalog, UriKind.Relative), Ct)).StatusCode);

        var refused = await admin.GetAsync(new Uri(FlagCatalog, UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        Assert.True(refused.Headers.RetryAfter?.Delta > TimeSpan.Zero, $"Retry-After is '{refused.Headers.RetryAfter}'");
        Assert.Equal("application/problem+json", refused.Content.Headers.ContentType?.MediaType);
        Assert.Equal(RateLimitingExtensions.ProblemType, (await refused.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("type").GetString());
    }

    [Fact]
    public async Task One_caller_past_its_window_leaves_the_others_as_they_were()
    {
        var spent = api.CreateClient().SignedInAs(Roles.Admin);
        for (var request = 0; request <= SensitivePermitLimit; request++)
            await spent.GetAsync(new Uri(FlagCatalog, UriKind.Relative), Ct);

        var other = await api.CreateClient().SignedInAs(Roles.Admin).GetAsync(new Uri(FlagCatalog, UriKind.Relative), Ct);
        var sameCallerElsewhere = await spent.GetAsync(new Uri("/api/lists", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await spent.GetAsync(new Uri(FlagCatalog, UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, other.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sameCallerElsewhere.StatusCode);
    }

    [Fact]
    public async Task Past_its_bucket_a_caller_gets_a_429_and_the_health_probes_are_never_limited()
    {
        var caller = api.CreateClient().SignedInAs(Roles.Member);
        HttpResponseMessage? refused = null;
        for (var request = 0; request < ApiFixture.TokenLimit * 2 && refused is null; request++)
        {
            var response = await caller.GetAsync(new Uri("/auth/user", UriKind.Relative), Ct);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
                refused = response;
        }

        var health = await caller.GetAsync(new Uri("/health", UriKind.Relative), Ct);
        var alive = await caller.GetAsync(new Uri("/alive", UriKind.Relative), Ct);

        Assert.NotNull(refused);
        Assert.True(refused.Headers.RetryAfter?.Delta > TimeSpan.Zero, $"Retry-After is '{refused.Headers.RetryAfter}'");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(HttpStatusCode.OK, alive.StatusCode);
    }
}
