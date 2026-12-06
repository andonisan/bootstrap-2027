using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.Modules.Todos.Features.Items;
using Bootstrap.Modules.Todos.Features.Lists;
using Bootstrap.Modules.Todos.Features.Lists.UseCases;

namespace Bootstrap.Modules.Todos.FunctionalTests;

/// <summary>
/// The model extracted from the code (docs/model/model.json) against what the running API does. A path the trace takes
/// and the model lacks fails the test: the extractor missed it. A path the model has and this run never took is a
/// warning, since one run doesn't exercise every branch.
/// </summary>
[Collection(nameof(TelemetryTests))]
public sealed class ModelTraceTests(ApiFixture api)
{
    private static readonly TimeSpan OutboxWait = TimeSpan.FromSeconds(30);

    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Completing_an_assigned_item_takes_no_path_the_model_lacks()
    {
        var create = await SendAsync(() => _client.PostAsJsonAsync("/api/lists", new { name = "Model" }, Ct), HttpStatusCode.Created);
        var list = (await create.Response.Content.ReadFromJsonAsync<ListSummary>(Ct))!;
        var add = await SendAsync(() => _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = "Model", assignee = "ines" }, Ct), HttpStatusCode.Created);
        var item = (await add.Response.Content.ReadFromJsonAsync<ItemView>(Ct))!;
        var complete = await SendAsync(() => _client.PostAsync($"/api/lists/{list.Id}/items/{item.Id}/complete", null, Ct), HttpStatusCode.OK);
        await MailedAsync(add.TraceId);
        await MailedAsync(complete.TraceId);

        var runtime = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var trace in new[] { create.TraceId, add.TraceId, complete.TraceId })
            runtime.UnionWith(ModelEdges.FromTrace([.. api.Telemetry.Spans.Where(span => span.TraceId == trace)]));
        var endpoints = runtime.Where(edge => !edge.StartsWith("event ", StringComparison.Ordinal)).Select(edge => edge.Split(" -> ")[0]).ToHashSet(StringComparer.Ordinal);
        var events = runtime.Select(edge => edge.Split(" -> ")[1]).Where(to => to.StartsWith("event ", StringComparison.Ordinal)).Select(to => to["event ".Length..]).ToHashSet(StringComparer.Ordinal);
        var model = ModelEdges.FromModel(LoadModel(), endpoints, events);

        Assert.Equal(3, endpoints.Count);
        Assert.Equal(["Assignment", "Completion"], events.Order(StringComparer.Ordinal));
        Assert.Contains("event Completion -> mail SMTP", runtime);
        var unknown = runtime.Except(model, StringComparer.Ordinal).ToArray();
        Assert.True(unknown.Length == 0, $"The trace shows edges docs/model/model.json lacks (run node scripts/model.mjs, or teach tools/Bootstrap.Model the convention):\n{string.Join('\n', unknown)}");
        foreach (var unexercised in model.Except(runtime, StringComparer.Ordinal))
            TestContext.Current.AddWarning($"The model has {unexercised}, which this run did not take.");
    }

    private static JsonElement LoadModel()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "model.json")));
        return document.RootElement.Clone();
    }

    /// <summary>Sends a request and finds its trace: the server span the request ended in.</summary>
    private async Task<(HttpResponseMessage Response, ActivityTraceId TraceId)> SendAsync(Func<Task<HttpResponseMessage>> send, HttpStatusCode expected)
    {
        var before = api.Telemetry.Spans.Count;
        var response = await send();
        Assert.Equal(expected, response.StatusCode);
        var path = response.RequestMessage!.RequestUri!.AbsolutePath;
        var server = await api.Telemetry.SpanAsync(
            span => span.Kind == ActivityKind.Server && Equals(span.GetTagItem("url.path"), path) && api.Telemetry.Spans.Skip(before).Contains(span), OutboxWait, Ct);
        return (response, server.TraceId);
    }

    /// <summary>Waits for the dispatch of the trace's event to end: its process span is exported after the mail and the inbox row.</summary>
    private Task MailedAsync(ActivityTraceId trace) =>
        api.Telemetry.SpanAsync(span => span.TraceId == trace && span.Kind == ActivityKind.Consumer && ModelEdges.EventOf(span) is not null, OutboxWait, Ct);
}
