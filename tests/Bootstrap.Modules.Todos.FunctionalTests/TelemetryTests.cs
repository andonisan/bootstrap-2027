using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Modules.Todos.Domain;
using Bootstrap.Modules.Todos.Features.Items;
using Bootstrap.Modules.Todos.Features.Lists;
using Bootstrap.Modules.Todos.Features.Lists.UseCases;
using Bootstrap.Modules.Todos.Telemetry;
using Bootstrap.Testing;
using OpenTelemetry.Metrics;

namespace Bootstrap.Modules.Todos.FunctionalTests;

[CollectionDefinition(nameof(TelemetryTests), DisableParallelization = true)]
public sealed class TelemetryCollection;

/// <summary>
/// The telemetry the API promises, read from the exporters the service defaults feed. The collection
/// runs alone, so a metric's change between two flushes is this test's own.
/// </summary>
[Collection(nameof(TelemetryTests))]
public sealed class TelemetryTests(ApiFixture api)
{
    private const string ItemsCompleted = "bootstrap.todos.items.completed";
    private const string ItemsReopened = "bootstrap.todos.items.reopened";
    private const string TimeToComplete = "bootstrap.todos.items.time_to_complete";
    private const string RulesBroken = "bootstrap.domain_rules.broken";
    private const string MailSend = "notifications.mail.send";

    // The outbox dispatches after the request has returned; its spans come within a poll or two.
    private static readonly TimeSpan OutboxWait = TimeSpan.FromSeconds(30);

    private readonly HttpClient _client = api.CreateClient();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Completing_an_item_emits_a_span_with_the_list_and_the_item_under_the_request_span()
    {
        var (listId, itemId) = await NewItemAsync("Span list");

        await PostOkAsync($"/api/lists/{listId}/items/{itemId}/complete");

        var span = Assert.Single(SpansOf("todos.item.complete", listId));
        Assert.Equal(TodosTelemetry.Name, span.Source.Name);
        Assert.Equal(itemId.ToString(), span.GetTagItem(TodosTelemetry.ItemIdTag));
        Assert.Equal(ActivityKind.Server, span.Parent?.Kind);
    }

    [Fact]
    public async Task Completing_an_item_twice_counts_it_once_and_records_how_long_it_took()
    {
        var (listId, itemId) = await NewItemAsync("Count once");
        var completed = Counter(ItemsCompleted);
        var durations = HistogramCount(TimeToComplete);

        await PostOkAsync($"/api/lists/{listId}/items/{itemId}/complete");
        await PostOkAsync($"/api/lists/{listId}/items/{itemId}/complete");

        Assert.Equal(completed + 1, Counter(ItemsCompleted));
        Assert.Equal(durations + 1, HistogramCount(TimeToComplete));
    }

    [Fact]
    public async Task Reopening_counts_only_an_item_that_was_done_and_logs_it_in_the_request_trace()
    {
        var (listId, itemId) = await NewItemAsync("Reopen");
        var reopened = Counter(ItemsReopened);

        await PostOkAsync($"/api/lists/{listId}/items/{itemId}/reopen");
        await PostOkAsync($"/api/lists/{listId}/items/{itemId}/complete");
        await PostOkAsync($"/api/lists/{listId}/items/{itemId}/reopen");

        Assert.Equal(reopened + 1, Counter(ItemsReopened));
        var log = Assert.Single(api.Telemetry.Logs, log => log.EventName == "ItemReopened" && Equals(log.Attributes["ItemId"], itemId));
        var spans = SpansOf("todos.item.reopen", listId);
        Assert.Contains(spans, span => span.TraceId == log.TraceId);
    }

    [Fact]
    public async Task A_broken_domain_rule_is_counted_by_its_rule_and_logged_in_the_request_trace()
    {
        var before = Counter(RulesBroken, ("rule", "list.full"));

        var listId = await BreakTheFullListRuleAsync();

        Assert.Equal(before + 1, Counter(RulesBroken, ("rule", "list.full")));
        var refused = Assert.Single(SpansOf("todos.item.add", listId), span => span.Status == ActivityStatusCode.Error);
        Assert.Equal("list.full", refused.GetTagItem("error.type"));
        Assert.Contains(api.Telemetry.Logs, log =>
            log.EventName == "DomainRuleBroken" && Equals(log.Attributes["Rule"], "list.full") && log.TraceId == refused.TraceId);
    }

    [Fact]
    public async Task A_problem_carries_the_trace_of_its_request_and_the_health_probes_are_not_traced()
    {
        await _client.GetAsync(new Uri("/health", UriKind.Relative), Ct);
        await _client.GetAsync(new Uri("/alive", UriKind.Relative), Ct);
        var path = $"/api/lists/{Guid.NewGuid()}";

        var response = await _client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<Microsoft.AspNetCore.Mvc.ProblemDetails>(Ct);
        var request = await api.Telemetry.SpanAsync(span => span.Kind == ActivityKind.Server && Equals(span.GetTagItem("url.path"), path), OutboxWait, Ct);
        Assert.Equal("Microsoft.AspNetCore", request.Source.Name);
        Assert.NotNull(request.GetTagItem("http.route"));
        Assert.Equal(request.TraceId.ToHexString(), ((JsonElement)problem!.Extensions["traceId"]!).GetString());
        Assert.Equal(path, problem.Instance);
        Assert.DoesNotContain(api.Telemetry.Spans, span => span.GetTagItem("url.path") is "/health" or "/alive");
    }

    [Fact]
    public async Task An_idle_outbox_polls_without_emitting_a_span()
    {
        var before = api.Telemetry.Spans.Count;

        // Before the polls were suppressed, each one was a root span. A request from a test running
        // alongside starts a root span too, so HTTP spans are left out: a poll is never one.
        await api.OutboxPolls.NextAsync(3, OutboxWait, Ct);

        Assert.DoesNotContain(api.Telemetry.Spans.Skip(before), span => span.ParentSpanId == default && span.GetTagItem("http.request.method") is null);
    }

    [Fact]
    public async Task Completing_an_assigned_item_continues_its_trace_through_the_outbox_to_the_mail()
    {
        var list = await ReadCreatedAsync<ListSummary>(await _client.PostAsJsonAsync("/api/lists", new { name = "Traced" }, Ct));
        var item = await ReadCreatedAsync<ItemView>(await _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = "Traced", assignee = "ines" }, Ct));

        await PostOkAsync($"/api/lists/{list.Id}/items/{item.Id}/complete");

        var complete = Assert.Single(SpansOf("todos.item.complete", list.Id));
        var request = complete.Parent!;
        Assert.Equal(ActivityKind.Server, request.Kind);
        var process = await api.Telemetry.SpanAsync(span => span.DisplayName == "process Completion" && span.TraceId == complete.TraceId, OutboxWait, Ct);
        Assert.Equal(ActivityKind.Consumer, process.Kind);
        Assert.Equal("Bootstrap.BuildingBlocks", process.Source.Name);
        Assert.Equal(complete.SpanId, process.ParentSpanId);
        var mail = await api.Telemetry.SpanAsync(span => span.DisplayName == MailSend && span.ParentSpanId == process.SpanId, OutboxWait, Ct);
        Assert.Equal(ActivityKind.Client, mail.Kind);
        Assert.Equal(request.TraceId, mail.TraceId);
        Assert.Contains(api.Telemetry.Spans, span => span.ParentSpanId == process.SpanId && span.Kind == ActivityKind.Client && span.DisplayName != MailSend);
    }

    [Fact]
    public async Task Every_metric_and_span_in_the_catalog_is_emitted_with_only_the_labels_it_declares()
    {
        var (listId, itemId) = await NewItemAsync("Catalog");
        var item = $"/api/lists/{listId}/items/{itemId}";
        await PostOkAsync($"{item}/complete");
        await PostOkAsync($"{item}/reopen");
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"{item}/assignee", new { assignee = "user-1" }, Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync($"{item}/due-date", new { dueDate = "2027-03-01" }, Ct)).StatusCode);
        await BreakTheFullListRuleAsync();
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(new Uri("/api/lists", UriKind.Relative), Ct)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync(new Uri($"/api/lists/{listId}", UriKind.Relative), Ct)).StatusCode);
        await ReadAndKeepAFlagAsync();
        api.FlushMetrics();

        var catalog = Catalog.Load();
        Assert.Equal(catalog.Metrics.Length, catalog.Metrics.DistinctBy(metric => metric.Name, StringComparer.Ordinal).Count());
        Assert.Equal(catalog.Spans.Length, catalog.Spans.Distinct(StringComparer.Ordinal).Count());
        foreach (var name in catalog.Spans)
            _ = await api.Telemetry.SpanAsync(span => span.DisplayName == name, OutboxWait, Ct);
        var emittedSpans = api.Telemetry.Spans.Select(span => span.DisplayName).ToHashSet(StringComparer.Ordinal);
        Assert.Empty(catalog.Spans.Except(emittedSpans, StringComparer.Ordinal));
        Assert.Empty(catalog.Metrics.Select(metric => metric.Name).Except(api.Telemetry.MetricNames, StringComparer.Ordinal));
        foreach (var metric in catalog.Metrics)
        {
            var snapshot = api.Telemetry.Latest(metric.Name)!;
            Assert.True(IsOfType(snapshot.MetricType, metric.Type), $"{metric.Name} is a {snapshot.MetricType}, not the catalog's {metric.Type}");
            Assert.Equal(metric.Unit, snapshot.Unit);
            var labels = LabelsOf(snapshot);
            Assert.True(labels.IsSubsetOf(metric.Labels), $"{metric.Name} has labels the catalog does not declare: {string.Join(", ", labels.Except(metric.Labels))}");
        }
    }

    /// <summary>An admin reads the flags and saves live-refresh as it is, so both admin use cases leave their spans.</summary>
    private async Task ReadAndKeepAFlagAsync()
    {
        var admin = api.CreateClient().SignedInAs(Roles.Admin);
        var catalog = await admin.GetFromJsonAsync<JsonElement>("/api/admin/flags", Ct);
        var flag = catalog.GetProperty("flags").EnumerateArray().Single(flag => flag.GetProperty("key").GetString() == "live-refresh");
        using var keep = new HttpRequestMessage(HttpMethod.Put, new Uri("/api/admin/flags/live-refresh", UriKind.Relative))
        {
            Content = JsonContent.Create(new { state = flag.GetProperty("state").GetString() }),
        };
        keep.Headers.TryAddWithoutValidation("If-Match", $"\"{flag.GetProperty("version").GetString()}\"");
        Assert.Equal(HttpStatusCode.OK, (await admin.SendAsync(keep, Ct)).StatusCode);
    }

    private async Task<(Guid ListId, Guid ItemId)> NewItemAsync(string name)
    {
        var list = await ReadCreatedAsync<ListSummary>(await _client.PostAsJsonAsync("/api/lists", new { name }, Ct));
        var item = await ReadCreatedAsync<ItemView>(await _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = "Telemetry" }, Ct));
        return (list.Id, item.Id);
    }

    private async Task<Guid> BreakTheFullListRuleAsync()
    {
        var list = await ReadCreatedAsync<ListSummary>(await _client.PostAsJsonAsync("/api/lists", new { name = "Full" }, Ct));
        for (var i = 0; i < TodoList.MaxItems; i++)
            await ReadCreatedAsync<ItemView>(await _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = $"Item {i}" }, Ct));

        var refused = await _client.PostAsJsonAsync($"/api/lists/{list.Id}/items", new { title = "One more" }, Ct);
        Assert.Equal(HttpStatusCode.UnprocessableEntity, refused.StatusCode);
        return list.Id;
    }

    private static async Task<T> ReadCreatedAsync<T>(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Ct))!;
    }

    private async Task PostOkAsync(string url) =>
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsync(url, null, Ct)).StatusCode);

    private List<Activity> SpansOf(string name, Guid listId) =>
        [.. api.Telemetry.Spans.Where(span => span.DisplayName == name && Equals(span.GetTagItem(TodosTelemetry.ListIdTag), listId.ToString()))];

    private long Counter(string metric, (string Key, string Value)? tag = null)
    {
        api.FlushMetrics();
        return PointsOf(metric)
            .Where(point => tag is not { } wanted || Tags(point).Any(pair => pair.Key == wanted.Key && Equals(pair.Value, wanted.Value)))
            .Sum(point => point.GetSumLong());
    }

    private long HistogramCount(string metric)
    {
        api.FlushMetrics();
        return PointsOf(metric).Sum(point => point.GetHistogramCount());
    }

    private IEnumerable<MetricPoint> PointsOf(string metric) => api.Telemetry.Latest(metric)?.MetricPoints ?? [];

    private static IEnumerable<KeyValuePair<string, object?>> Tags(MetricPoint point)
    {
        foreach (var tag in point.Tags)
            yield return tag;
    }

    private static HashSet<string> LabelsOf(MetricSnapshot snapshot) =>
        snapshot.MetricPoints.SelectMany(Tags).Select(tag => tag.Key).ToHashSet(StringComparer.Ordinal);

    private static bool IsOfType(MetricType type, string declared) => declared switch
    {
        "counter" => type is MetricType.LongSum or MetricType.DoubleSum,
        "updowncounter" => type is MetricType.LongSumNonMonotonic or MetricType.DoubleSumNonMonotonic,
        "histogram" => type is MetricType.Histogram or MetricType.ExponentialHistogram,
        "gauge" => type is MetricType.LongGauge or MetricType.DoubleGauge,
        _ => false,
    };

    private sealed record CatalogMetric(string Name, string Type, string Unit, string[] Labels);

    private sealed record Catalog(CatalogMetric[] Metrics, string[] Spans)
    {
        public static Catalog Load() =>
            JsonSerializer.Deserialize<Catalog>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "telemetry-catalog.json")), JsonSerializerOptions.Web)
            ?? throw new InvalidOperationException("telemetry-catalog.json is empty");
    }
}
