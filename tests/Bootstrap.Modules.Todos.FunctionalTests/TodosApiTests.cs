using System.Net;
using System.Net.Http.Json;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Endpoints;
using Microsoft.AspNetCore.Mvc;

namespace Bootstrap.Modules.Todos.FunctionalTests;

public sealed class TodosApiTests(ApiFixture api)
{
    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<ListSummary> CreateListAsync(string name)
    {
        var response = await _client.PostAsJsonAsync("/api/lists", new { name }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ListSummary>(Ct))!;
    }

    private async Task<ItemView> AddItemAsync(Guid listId, object body)
    {
        var response = await _client.PostAsJsonAsync($"/api/lists/{listId}/items", body, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ItemView>(Ct))!;
    }

    [Fact]
    public async Task The_health_check_logs_in_to_SQL_Server_and_reports_healthy()
    {
        var response = await _client.GetAsync(new Uri("/health", UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task A_list_is_created_filled_and_completed()
    {
        var list = await CreateListAsync("Moving house");
        var item = await AddItemAsync(list.Id, new { title = "Book the van", dueDate = "2027-03-01", assignee = "user-1" });

        var completed = await _client.PostAsync($"/api/lists/{list.Id}/items/{item.Id}/complete", null, Ct);
        var details = await _client.GetFromJsonAsync<ListDetails>($"/api/lists/{list.Id}", Ct);
        var lists = await _client.GetFromJsonAsync<ListSummary[]>("/api/lists", Ct);

        Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
        var stored = Assert.Single(details!.Items);
        Assert.Equal("Book the van", stored.Title);
        Assert.Equal(new DateOnly(2027, 3, 1), stored.DueDate);
        Assert.Equal("user-1", stored.Assignee);
        Assert.True(stored.IsDone);
        Assert.False(stored.IsOverdue);
        Assert.Contains(new ListSummary(list.Id, "Moving house", 1, 1), lists!);
    }

    [Fact]
    public async Task An_item_is_reopened_reassigned_and_given_another_due_date()
    {
        var list = await CreateListAsync("Garden");
        var item = await AddItemAsync(list.Id, new { title = "Cut the grass" });
        var itemUrl = $"/api/lists/{list.Id}/items/{item.Id}";
        await _client.PostAsync($"{itemUrl}/complete", null, Ct);

        await _client.PostAsync($"{itemUrl}/reopen", null, Ct);
        await _client.PutAsJsonAsync($"{itemUrl}/assignee", new { assignee = "user-2" }, Ct);
        var dueDateSet = await _client.PutAsJsonAsync($"{itemUrl}/due-date", new { dueDate = "2000-01-01" }, Ct);

        var view = await dueDateSet.Content.ReadFromJsonAsync<ItemView>(Ct);
        Assert.False(view!.IsDone);
        Assert.Equal("user-2", view.Assignee);
        Assert.True(view.IsOverdue);
    }

    [Fact]
    public async Task An_invalid_request_is_a_validation_problem()
    {
        var response = await _client.PostAsJsonAsync("/api/lists", new { name = "" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        Assert.Contains(nameof(CreateListRequest.Name), problem!.Errors.Keys);
    }

    [Fact]
    public async Task A_too_long_assignee_is_a_validation_problem()
    {
        var list = await CreateListAsync("Errands");
        var item = await AddItemAsync(list.Id, new { title = "Post a letter" });

        var response = await _client.PutAsJsonAsync(
            $"/api/lists/{list.Id}/items/{item.Id}/assignee", new { assignee = new string('u', Item.AssigneeMaxLength + 1) }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_broken_domain_rule_is_an_unprocessable_problem()
    {
        var list = await CreateListAsync("Full list");
        for (var i = 0; i < TodoList.MaxItems; i++)
            await AddItemAsync(list.Id, new { title = $"Item {i}" });

        var response = await _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = "One more" }, Ct);

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Ct);
        Assert.Equal("urn:bootstrap:rule:list.full", problem!.Type);
    }

    [Fact]
    public async Task Unknown_lists_and_items_are_not_found()
    {
        var list = await CreateListAsync("Lonely");

        var missingList = await _client.GetAsync($"/api/lists/{Guid.NewGuid()}", Ct);
        var missingItem = await _client.PostAsync($"/api/lists/{list.Id}/items/{Guid.NewGuid()}/complete", null, Ct);
        var missingTarget = await _client.PostAsJsonAsync($"/api/lists/{Guid.NewGuid()}/items", new { title = "Nowhere" }, Ct);

        Assert.Equal(HttpStatusCode.NotFound, missingList.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingItem.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missingTarget.StatusCode);
    }
}
