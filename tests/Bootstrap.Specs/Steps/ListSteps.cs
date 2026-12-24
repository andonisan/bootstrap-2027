using System.Net;
using System.Net.Http.Json;
using Bootstrap.Specs.Support;
using Bootstrap.Testing;
using Reqnroll;

namespace Bootstrap.Specs.Steps;

[Binding]
public sealed class ListSteps(ScenarioState state)
{
    private HttpClient Client => state.Client;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Given("a list called {string}")]
    public async Task GivenAListCalled(string name)
    {
        var response = await Client.PostAsJsonAsync("/api/lists", new { name }, Ct);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        state.ListId = (await response.Content.ReadFromJsonAsync<ListSummary>(Ct))!.Id;
    }

    [Given("the list has the item {string}")]
    public Task GivenTheItem(string title) => AddedAsync(new { title });

    [Given("the list has the item {string} assigned to {word}")]
    public Task GivenTheItemAssignedTo(string title, string person) => AddedAsync(new { title, assignee = state.Assignee(person) });

    [Given("the list has the item {string} due on {date}")]
    public Task GivenTheItemDueOn(string title, DateOnly dueDate) => AddedAsync(new { title, dueDate });

    [Given("the list has the item {string} assigned to {word} and overdue")]
    public Task GivenTheOverdueItem(string title, string person) =>
        AddedAsync(new { title, assignee = state.Assignee(person), dueDate = DateOnly.FromDateTime(TimeProvider.System.GetUtcNow().UtcDateTime).AddDays(-1) });

    [When("I nudge {string}")]
    public Task WhenINudge(string title) => WhenINudgeTimes(title, 1);

    [When("I nudge {string} {int} times")]
    public async Task WhenINudgeTimes(string title, int times)
    {
        using var coordinator = Hooks.App.CreateClient().SignedInAs("admin");
        for (var i = 0; i < times; i++)
            state.LastResponse = await coordinator.PostAsync(new Uri($"{state.ItemUrl(title)}/nudge", UriKind.Relative), null, Ct);
    }

    [Given("the list already has {int} items")]
    public async Task GivenTheListAlreadyHas(int count)
    {
        for (var i = 1; i <= count; i++)
            await AddedAsync(new { title = $"Item {i}" });
    }

    [When("I add the item {string}")]
    public Task WhenIAddTheItem(string title) => AddAsync(new { title });

    [When("I add {string} for {word}, due on {date}")]
    public Task WhenIAddFor(string title, string person, DateOnly dueDate) => AddAsync(new { title, assignee = state.Assignee(person), dueDate });

    [When("I add an item with a title of {int} characters")]
    public Task WhenIAddAnItemWithATitleOf(int length) => AddAsync(new { title = new string('t', length) });

    [Given("I complete {string}")]
    [When("I complete {string}")]
    [When("I complete {string} again")]
    public async Task WhenIComplete(string title)
    {
        state.LastResponse = await Client.PostAsync(new Uri($"{state.ItemUrl(title)}/complete", UriKind.Relative), null, Ct);
        if (state.LastResponse.IsSuccessStatusCode)
            state.FirstCompletion.TryAdd(title, (await state.LastResponse.Content.ReadFromJsonAsync<ItemView>(Ct))!.CompletedAt!.Value);
    }

    [When("I complete an item the list does not have")]
    public async Task WhenICompleteAMissingItem() =>
        state.LastResponse = await Client.PostAsync(new Uri($"{state.ListUrl}/items/{Guid.NewGuid()}/complete", UriKind.Relative), null, Ct);

    [When("I assign {string} to {word}")]
    public async Task WhenIAssign(string title, string person) =>
        state.LastResponse = await Client.PutAsJsonAsync($"{state.ItemUrl(title)}/assignee", new { assignee = state.Assignee(person) }, Ct);

    [When("I assign {string} to a name of {int} characters")]
    public async Task WhenIAssignToANameOf(string title, int length) =>
        state.LastResponse = await Client.PutAsJsonAsync($"{state.ItemUrl(title)}/assignee", new { assignee = new string('a', length) }, Ct);

    [When("I set the due date of {string} to {date}")]
    public async Task WhenISetTheDueDate(string title, DateOnly dueDate) =>
        state.LastResponse = await Client.PutAsJsonAsync($"{state.ItemUrl(title)}/due-date", new { dueDate }, Ct);

    [Then("the request is accepted")]
    public void ThenAccepted() => Assert.True(Last.IsSuccessStatusCode, $"{(int)Last.StatusCode} {Last.StatusCode}");

    [Then("the request is refused, with an error on {word}")]
    public async Task ThenRefusedWithAnErrorOn(string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, Last.StatusCode);
        var problem = await Last.Content.ReadFromJsonAsync<Problem>(Ct);
        Assert.Contains(field, problem!.Errors!.Keys);
    }

    [Then("the request is refused by the rule {string}")]
    public async Task ThenRefusedByTheRule(string rule)
    {
        Assert.Equal(HttpStatusCode.UnprocessableEntity, Last.StatusCode);
        Assert.Equal($"urn:bootstrap:rule:{rule}", (await Last.Content.ReadFromJsonAsync<Problem>(Ct))!.Type);
    }

    [Then("the request is refused as not found")]
    public void ThenNotFound() => Assert.Equal(HttpStatusCode.NotFound, Last.StatusCode);

    [Then("the list has {int} item(s)")]
    public async Task ThenTheListHas(int count) => Assert.Equal(count, (await DetailsAsync()).Items.Length);

    [Then("the list shows {int} of {int} items done")]
    public async Task ThenTheListShows(int done, int items)
    {
        var lists = await Client.GetFromJsonAsync<ListSummary[]>("/api/lists", Ct);
        var list = Assert.Single(lists!, summary => summary.Id == state.ListId);
        Assert.Equal((items, done), (list.ItemCount, list.DoneCount));
    }

    [Then("{string} is open, assigned to {word} and due on {date}")]
    public async Task ThenIsOpenAssignedAndDue(string title, string person, DateOnly dueDate)
    {
        var item = await ItemAsync(title);
        Assert.Equal((false, state.Assignee(person), dueDate), (item.IsDone, item.Assignee, item.DueDate));
    }

    [Then("{string} is done")]
    public async Task ThenIsDone(string title)
    {
        var item = await ItemAsync(title);
        Assert.True(item.IsDone);
        Assert.NotNull(item.CompletedAt);
    }

    [Then("{string} keeps the time it was first completed")]
    public async Task ThenKeepsTheFirstCompletion(string title) => Assert.Equal(state.FirstCompletion[title], (await ItemAsync(title)).CompletedAt);

    [Then("{string} is assigned to {word}")]
    public async Task ThenIsAssignedTo(string title, string person) => Assert.Equal(state.Assignee(person), (await ItemAsync(title)).Assignee);

    [Then("{string} is still due on {date}")]
    public async Task ThenIsStillDueOn(string title, DateOnly dueDate) => Assert.Equal(dueDate, (await ItemAsync(title)).DueDate);

    [Then("{string} is overdue")]
    public async Task ThenIsOverdue(string title) => Assert.True((await ItemAsync(title)).IsOverdue);

    [Then("{string} is not overdue")]
    public async Task ThenIsNotOverdue(string title) => Assert.False((await ItemAsync(title)).IsOverdue);

    private HttpResponseMessage Last => state.LastResponse ?? throw new InvalidOperationException("No step has sent a request yet.");

    private async Task AddAsync(object body)
    {
        state.LastResponse = await Client.PostAsJsonAsync($"{state.ListUrl}/items", body, Ct);
        if (state.LastResponse.StatusCode == HttpStatusCode.Created)
        {
            var item = (await state.LastResponse.Content.ReadFromJsonAsync<ItemView>(Ct))!;
            state.Remember(item.Title, item.Id);
        }
    }

    private async Task AddedAsync(object body)
    {
        await AddAsync(body);
        Assert.Equal(HttpStatusCode.Created, Last.StatusCode);
    }

    private async Task<ListDetails> DetailsAsync() => (await Client.GetFromJsonAsync<ListDetails>(state.ListUrl, Ct))!;

    private async Task<ItemView> ItemAsync(string title) => Assert.Single((await DetailsAsync()).Items, item => item.Id == state.Item(title));
}
