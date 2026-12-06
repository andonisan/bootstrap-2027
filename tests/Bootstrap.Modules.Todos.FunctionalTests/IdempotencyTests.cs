using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Features.Items;
using Bootstrap.Modules.Todos.Features.Lists;
using Bootstrap.Modules.Todos.Persistence;
using Microsoft.EntityFrameworkCore;
using Bootstrap.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>The Idempotency-Key header on the creating POSTs: a retry gets the first response, and the command runs once.</summary>
public sealed class IdempotencyTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string NewKey() => Guid.NewGuid().ToString("N");

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body, string? key)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, path) { Content = JsonContent.Create(body) };
        if (key is not null)
            request.Headers.Add(IdempotencyExtensions.Header, key);
        return client.SendAsync(request, Ct);
    }

    private async Task<int> ListsNamedAsync(string name)
    {
        await using var scope = api.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TodosDbContext>().Lists.CountAsync(list => list.Name == Domain.ListName.Create(name).OrThrow(), Ct);
    }

    [Fact]
    public async Task A_retry_with_the_same_key_gets_the_first_response_and_creates_nothing_more()
    {
        var name = $"Idem {NewKey()}"[..30];
        var key = NewKey();

        var first = await PostAsync(_client, "/api/lists", new { name }, key);
        var retry = await PostAsync(_client, "/api/lists", new { name }, key);

        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
        Assert.Equal(first.Headers.Location, retry.Headers.Location);
        Assert.Equal(await first.Content.ReadFromJsonAsync<ListSummary>(Ct), await retry.Content.ReadFromJsonAsync<ListSummary>(Ct));
        Assert.False(first.Headers.Contains(IdempotencyExtensions.ReplayedHeader));
        Assert.Equal(["true"], retry.Headers.GetValues(IdempotencyExtensions.ReplayedHeader));
        Assert.Equal(1, await ListsNamedAsync(name));
    }

    [Fact]
    public async Task The_same_key_with_another_body_is_a_422_problem()
    {
        var key = NewKey();
        await PostAsync(_client, "/api/lists", new { name = "First body" }, key);

        var reused = await PostAsync(_client, "/api/lists", new { name = "Second body" }, key);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, reused.StatusCode);
        var problem = await reused.Content.ReadFromJsonAsync<JsonElement>(Ct);
        Assert.Equal(IdempotencyExtensions.ReusedType, problem.GetProperty("type").GetString());
    }

    [Fact]
    public async Task Without_the_header_every_post_creates_and_a_key_too_long_is_a_400()
    {
        var name = $"NoKey {NewKey()}"[..30];

        await PostAsync(_client, "/api/lists", new { name }, null);
        await PostAsync(_client, "/api/lists", new { name }, null);
        var tooLong = await PostAsync(_client, "/api/lists", new { name }, new string('k', IdempotentRequest.KeyMaxLength + 1));

        Assert.Equal(2, await ListsNamedAsync(name));
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.True((await tooLong.Content.ReadFromJsonAsync<JsonElement>(Ct)).GetProperty("errors").TryGetProperty(IdempotencyExtensions.Header, out _));
    }

    [Fact]
    public async Task A_failed_command_stores_nothing_and_the_key_can_be_retried()
    {
        var key = NewKey();

        var invalid = await PostAsync(_client, "/api/lists", new { name = "" }, key);
        var fixedUp = await PostAsync(_client, "/api/lists", new { name = "Fixed up" }, key);

        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Equal(HttpStatusCode.Created, fixedUp.StatusCode);
    }

    [Fact]
    public async Task The_same_key_from_two_people_is_two_requests()
    {
        var name = $"Two {NewKey()}"[..30];
        var key = NewKey();

        await PostAsync(api.CreateClient().SignedInAs(Roles.Member, "idem-a"), "/api/lists", new { name }, key);
        await PostAsync(api.CreateClient().SignedInAs(Roles.Member, "idem-b"), "/api/lists", new { name }, key);

        Assert.Equal(2, await ListsNamedAsync(name));
    }

    [Fact]
    public async Task Duplicates_at_once_add_one_item_and_all_get_its_response()
    {
        var list = await (await PostAsync(_client, "/api/lists", new { name = "Duplicates" }, null)).Content.ReadFromJsonAsync<ListSummary>(Ct);
        var key = NewKey();
        var body = new { title = "Only once", assignee = "user-1" };

        var responses = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => PostAsync(_client, $"/api/lists/{list!.Id}/items", body, key)));

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var items = await Task.WhenAll(responses.Select(response => response.Content.ReadFromJsonAsync<ItemView>(Ct)));
        Assert.Single(items.Select(item => item!.Id).Distinct());
        await using var scope = api.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<TodosDbContext>();
        Assert.Single((await db.ReadListAsync(Domain.ListId.From(list!.Id), Ct))!.Items);
        Assert.Equal(1, await db.Outbox.CountAsync(message => message.Payload.Contains(items[0]!.Id.ToString()), Ct));
    }
}
