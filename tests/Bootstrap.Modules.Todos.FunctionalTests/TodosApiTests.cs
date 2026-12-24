using System.Net.Http.Json;
using System.Net;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.BuildingBlocks.Persistence;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Features.Items;
using Bootstrap.Modules.Todos.Features.Lists.UseCases;
using Bootstrap.Modules.Todos.Features.Lists;
using Bootstrap.Modules.Todos.Persistence;
using Bootstrap.Testing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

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
        var details = await _client.GetFromJsonAsync<GetList.ListDetails>($"/api/lists/{list.Id}", Ct);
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
    public async Task An_overdue_item_is_nudged_by_an_admin_once_a_day()
    {
        var list = await CreateListAsync("The fair");
        var item = await AddItemAsync(list.Id, new { title = "Book the hall", assignee = "bea", dueDate = "2000-01-01" });
        var nudge = $"/api/lists/{list.Id}/items/{item.Id}/nudge";
        var admin = api.CreateClient().SignedInAs(Roles.Admin);

        var member = await _client.PostAsync(nudge, null, Ct);
        var first = await admin.PostAsync(nudge, null, Ct);
        var second = await admin.PostAsync(nudge, null, Ct);

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity), (member.StatusCode, first.StatusCode, second.StatusCode));
    }

    [Fact]
    public async Task An_invalid_request_is_a_validation_problem()
    {
        var response = await _client.PostAsJsonAsync("/api/lists", new { name = "" }, Ct);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ValidationProblemDetails>(Ct);
        Assert.Contains(nameof(CreateList.Request.Name), problem!.Errors.Keys);
    }

    [Fact]
    public async Task A_too_long_assignee_is_a_validation_problem()
    {
        var list = await CreateListAsync("Errands");
        var item = await AddItemAsync(list.Id, new { title = "Post a letter" });

        var response = await _client.PutAsJsonAsync(
            $"/api/lists/{list.Id}/items/{item.Id}/assignee", new { assignee = new string('u', Assignee.MaxLength + 1) }, Ct);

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

    [Fact]
    public async Task Concurrent_additions_to_a_nearly_full_list_never_go_past_its_maximum()
    {
        var list = await CreateListAsync("Race");
        for (var i = 0; i < TodoList.MaxItems - 1; i++)
            await AddItemAsync(list.Id, new { title = $"Item {i}" });

        var responses = await Task.WhenAll(Enumerable.Range(0, 5)
            .Select(i => _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = $"Racer {i}" }, Ct)));

        var codes = responses.Select(response => response.StatusCode).ToArray();
        Assert.Single(codes, HttpStatusCode.Created);
        Assert.All(codes, code => Assert.Contains(code, new[] { HttpStatusCode.Created, HttpStatusCode.Conflict, HttpStatusCode.UnprocessableEntity }));
        var details = await _client.GetFromJsonAsync<GetList.ListDetails>($"/api/lists/{list.Id}", Ct);
        Assert.Equal(TodoList.MaxItems, details!.Items.Count);
    }

    [Fact]
    public async Task Of_two_changes_to_the_same_list_read_at_once_the_second_save_is_a_conflict()
    {
        var list = await CreateListAsync("Two writers");
        await using var first = api.Services.CreateAsyncScope();
        await using var second = api.Services.CreateAsyncScope();
        var firstDb = first.ServiceProvider.GetRequiredService<TodosDbContext>();
        var secondDb = second.ServiceProvider.GetRequiredService<TodosDbContext>();
        var id = ListId.From(list.Id);
        var mine = await firstDb.Lists.Include(l => l.Items).SingleAsync(l => l.Id == id, Ct);
        var theirs = await secondDb.Lists.Include(l => l.Items).SingleAsync(l => l.Id == id, Ct);
        var created = CreatedAt.From(new DateTimeOffset(2027, 3, 1, 9, 0, 0, TimeSpan.Zero));

        var saved = await firstDb.SaveAsync(mine.AddItem(ItemDraft.Create("Mine", null, null).OrThrow(), created).OrThrow(), TodosErrors.ListChanged, Ct);
        var refused = await secondDb.SaveAsync(theirs.AddItem(ItemDraft.Create("Theirs", null, null).OrThrow(), created).OrThrow(), TodosErrors.ListChanged, Ct);

        Assert.Equal("Mine", saved.OrThrow().Title.Value);
        Assert.True(refused is Error error && error == TodosErrors.ListChanged);
        var details = await _client.GetFromJsonAsync<GetList.ListDetails>($"/api/lists/{list.Id}", Ct);
        Assert.Equal(["Mine"], details!.Items.Select(item => item.Title));
    }
}
