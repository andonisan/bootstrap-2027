using System.Net;
using System.Net.Http.Json;
using Aspire.Hosting;
using Bootstrap.AppHost;

namespace Bootstrap.ChaosTests;

/// <summary>The duplicated request of docs/chaos.md: a client that retries a slow POST with the same Idempotency-Key.</summary>
public sealed class DuplicateRequestTests(ChaosApp chaos) : IAsyncLifetime
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Created(Guid Id);

    private sealed record ListView(Created[] Items);

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await chaos.RunAsync("api", Chaos.OffCommand);

    [Fact]
    public async Task A_duplicated_request_creates_one_item_and_sends_one_mail()
    {
        var list = await chaos.Api.PostAsJsonAsync("/api/lists", new { name = $"Duplicate {Guid.NewGuid():N}"[..30] }, Ct);
        var listId = (await list.Content.ReadFromJsonAsync<Created>(Ct))!.Id;
        var address = Outbox.NewAddress("duplicate");
        var key = Guid.NewGuid().ToString("N");
        await chaos.RunAsync("api", Chaos.LatencyCommand, new([new InteractionInput { Name = Chaos.MillisecondsArgument, InputType = InputType.Number, Value = "1000" }]));

        var responses = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ =>
        {
            var request = new HttpRequestMessage(HttpMethod.Post, $"/api/lists/{listId}/items") { Content = JsonContent.Create(new { title = "Sent twice", assignee = address }) };
            request.Headers.Add("Idempotency-Key", key);
            return chaos.Api.SendAsync(request, Ct);
        }));
        await chaos.RunAsync("api", Chaos.OffCommand);

        Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
        var ids = await Task.WhenAll(responses.Select(async response => (await response.Content.ReadFromJsonAsync<Created>(Ct))!.Id));
        Assert.Single(ids.Distinct());
        Assert.Single(responses, response => response.Headers.Contains("Idempotent-Replayed"));
        Assert.Single((await chaos.Api.GetFromJsonAsync<ListView>($"/api/lists/{listId}", Ct))!.Items);
        Assert.Equal(1, await chaos.MailsAsync(address, "Assigned to you: Sent twice", count => count > 0));
    }
}
