using System.Net;
using Aspire.Hosting;
using Bootstrap.AppHost;

namespace Bootstrap.ChaosTests;

/// <summary>Keycloak down: the sessions the server keeps go on working, and signing in says it cannot.</summary>
public sealed class KeycloakTests(ChaosApp chaos)
{
    [Fact]
    public async Task While_Keycloak_is_paused_a_signed_in_user_keeps_working_and_signing_in_is_a_503_problem()
    {
        await chaos.RunAsync("keycloak", Chaos.PauseCommand);
        try
        {
            var (lists, _) = await chaos.Api.TimedGetAsync("/api/lists");
            var (signIn, elapsed) = await chaos.Anonymous.TimedGetAsync("/auth/login?returnUrl=/");

            Assert.Equal(HttpStatusCode.OK, lists.StatusCode);
            var problem = await Problems.AssertProblemAsync(signIn, HttpStatusCode.ServiceUnavailable);
            Assert.Equal("urn:bootstrap:identity-provider-unavailable", problem.GetProperty("type").GetString());
            Assert.Equal(TimeSpan.FromSeconds(30), signIn.Headers.RetryAfter?.Delta);
            Assert.True(elapsed < TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds + 2), $"took {elapsed}");
        }
        finally
        {
            await chaos.RunAsync("keycloak", Chaos.ResumeCommand);
        }

        using var noRedirects = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = chaos.Anonymous.BaseAddress };
        var (afterResume, _) = await noRedirects.TimedGetAsync("/auth/login?returnUrl=/");
        Assert.Equal(HttpStatusCode.Redirect, afterResume.StatusCode);
        Assert.StartsWith("/realms/bootstrap/", afterResume.Headers.Location?.AbsolutePath, StringComparison.Ordinal);
    }
}
