using System.Net;
using System.Net.Http.Json;
using Bootstrap.Specs.Support;
using Bootstrap.Testing;
using Reqnroll;

namespace Bootstrap.Specs.Steps;

/// <summary>The steps of Features/Session.feature: who the caller is, and what the API answers them.</summary>
[Binding]
public sealed class SessionSteps(ScenarioState state)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Given("I am not signed in")]
    public void GivenIAmNotSignedIn() => state.Client.WithoutSession();

    [Given("I am signed in as {word}")]
    public void GivenIAmSignedInAs(string role) => state.Client.SignedInAs(role);

    [When("I read the lists")]
    public async Task WhenIReadTheLists() =>
        state.LastResponse = await state.Client.GetAsync(new Uri("/api/lists", UriKind.Relative), Ct);

    [When("I read the feature flags")]
    public async Task WhenIReadTheFeatureFlags() =>
        state.LastResponse = await state.Client.GetAsync(new Uri("/api/admin/flags", UriKind.Relative), Ct);

    [When("I create the list {string}")]
    public async Task WhenICreateTheList(string name) =>
        state.LastResponse = await state.Client.PostAsJsonAsync("/api/lists", new { name }, Ct);

    [Then("the request is refused as not signed in")]
    public void ThenNotSignedIn() => Assert.Equal(HttpStatusCode.Unauthorized, state.LastResponse?.StatusCode);

    [Then("the request is refused as forbidden")]
    public void ThenForbidden() => Assert.Equal(HttpStatusCode.Forbidden, state.LastResponse?.StatusCode);
}
