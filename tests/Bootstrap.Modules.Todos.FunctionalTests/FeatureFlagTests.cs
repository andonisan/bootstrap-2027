using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.Modules.Todos.Features.Items;
using Bootstrap.Modules.Todos.Features.Lists;
using Bootstrap.Modules.Todos.Features.Lists.UseCases;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>
/// The due-dates flag on the whole API, in both states. The fixture runs with it on, as the AppHost does. The test with
/// it off turns the kill switch on for the running server and back off at the end, so it runs in the collection that
/// runs alone: no other test sees the flag off.
/// </summary>
[Collection(nameof(TelemetryTests))]
public sealed class FeatureFlagTests(ApiFixture api)
{
    private const string KillSwitch = "FeatureFlags:ForceOff:due-dates";

    // What the status-code pages write for a route that does not exist; FlagGateTests compares the two directly.
    private const string NoSuchRoute = "type=https://tools.ietf.org/html/rfc9110#section-15.5.5;title=Not Found;status=404";

    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<(string List, string Item)> NewItemAsync()
    {
        var list = await (await _client.PostAsJsonAsync("/api/lists", new { name = "Flags" }, Ct)).Content.ReadFromJsonAsync<ListSummary>(Ct);
        var item = await (await _client.PostAsJsonAsync($"/api/lists/{list!.Id}/items", new { title = "Flagged", dueDate = "2027-03-01" }, Ct)).Content.ReadFromJsonAsync<ItemView>(Ct);
        return ($"/api/lists/{list.Id}", $"/api/lists/{list.Id}/items/{item!.Id}");
    }

    [Fact]
    public async Task With_the_flag_on_the_features_list_it_and_a_due_date_can_be_changed()
    {
        var (_, item) = await NewItemAsync();

        var features = await _client.GetFromJsonAsync<string[]>("/api/features", Ct);
        var changed = await _client.PutAsJsonAsync($"{item}/due-date", new { dueDate = "2027-04-01" }, Ct);

        Assert.Contains("due-dates", features!);
        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(new DateOnly(2027, 4, 1), (await changed.Content.ReadFromJsonAsync<ItemView>(Ct))!.DueDate);
    }

    [Fact]
    public async Task With_the_kill_switch_on_changing_a_due_date_is_a_route_that_does_not_exist()
    {
        var (list, item) = await NewItemAsync();
        var configuration = api.Services.GetRequiredService<IConfiguration>();
        configuration[KillSwitch] = "true";
        try
        {
            var features = await _client.GetFromJsonAsync<string[]>("/api/features", Ct);
            var hidden = await _client.PutAsJsonAsync($"{item}/due-date", new { dueDate = "2027-04-01" }, Ct);
            var details = await _client.GetFromJsonAsync<GetList.ListDetails>(list, Ct);

            Assert.DoesNotContain("due-dates", features!);
            Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
            Assert.Equal("application/problem+json", hidden.Content.Headers.ContentType?.MediaType);
            Assert.Equal(NoSuchRoute, await ProblemAsync(hidden));
            Assert.Equal(new DateOnly(2027, 3, 1), Assert.Single(details!.Items).DueDate);
        }
        finally
        {
            configuration[KillSwitch] = "false";
        }

        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"{item}/due-date", new { dueDate = "2027-04-01" }, Ct)).StatusCode);
    }

    private static async Task<string> ProblemAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync(Ct));
        return string.Join(';', document.RootElement.EnumerateObject().Where(p => p.Name is not ("traceId" or "instance")).Select(p => $"{p.Name}={p.Value}"));
    }
}
