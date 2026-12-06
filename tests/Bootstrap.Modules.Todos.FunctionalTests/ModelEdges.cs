using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Bootstrap.Modules.Todos.FunctionalTests;

internal static partial class ModelEdges
{
    private const string SqlClient = "OpenTelemetry.Instrumentation.SqlClient";
    private const string MailSend = "notifications.mail.send";

    public static IReadOnlySet<string> FromModel(JsonElement model, IReadOnlySet<string> endpoints, IReadOnlySet<string> events)
    {
        var edges = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var endpoint in model.GetProperty("endpoints").EnumerateArray())
        {
            var name = $"{endpoint.GetProperty("method").GetString()} {endpoint.GetProperty("route").GetString()}";
            if (!endpoints.Contains(name))
                continue;
            foreach (var table in endpoint.GetProperty("writes").EnumerateArray())
                edges.Add($"{name} -> insert {table.GetString()}");
            foreach (var sent in endpoint.GetProperty("integrationEvents").EnumerateArray())
                edges.Add($"{name} -> event {sent.GetString()}");
        }
        foreach (var handler in model.GetProperty("handlers").EnumerateArray())
        {
            var handled = handler.GetProperty("event").GetString()!;
            if (!events.Contains(handled))
                continue;
            foreach (var effect in handler.GetProperty("effects").EnumerateArray())
            {
                var kind = effect.GetProperty("kind").GetString() == "write" ? "insert" : effect.GetProperty("kind").GetString();
                edges.Add($"event {handled} -> {kind} {effect.GetProperty("target").GetString()}");
            }
        }
        return edges;
    }

    public static IReadOnlySet<string> FromTrace(IReadOnlyList<Activity> trace)
    {
        var bySpan = trace.ToDictionary(span => span.SpanId);
        var edges = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var span in trace)
        {
            if (span.Kind == ActivityKind.Consumer && EventOf(span) is { } sent && Owner(span, bySpan) is { } sender)
                edges.Add($"{sender} -> event {sent}");
            if (Owner(span, bySpan) is not { } owner)
                continue;
            if (span.DisplayName == MailSend)
                edges.Add($"{owner} -> mail SMTP");
            if (span.Source.Name == SqlClient)
                edges.UnionWith(InsertedTables(span).Select(table => $"{owner} -> insert {table}"));
        }
        return edges;
    }

    private static string? Owner(Activity span, IReadOnlyDictionary<ActivitySpanId, Activity> bySpan)
    {
        for (var current = bySpan.GetValueOrDefault(span.ParentSpanId); current is not null; current = bySpan.GetValueOrDefault(current.ParentSpanId))
        {
            if (current.Kind == ActivityKind.Consumer && EventOf(current) is { } handled)
                return $"event {handled}";
            if (current.Kind == ActivityKind.Server && current.GetTagItem("http.route") is string route)
                return $"{current.GetTagItem("http.request.method")} {Route(route)}";
        }
        return null;
    }

    public static string? EventOf(Activity span) =>
        span.GetTagItem("messaging.destination.name") is string type ? type.Split('.')[^1] : null;

    public static string Route(string route) => route.Length > 1 ? route.TrimEnd('/') : route;

    private static IEnumerable<string> InsertedTables(Activity span) =>
        span.GetTagItem("db.query.text") is string sql
            ? Insert().Matches(sql).Select(match => $"{match.Groups["schema"].Value}.{match.Groups["table"].Value}").Distinct(StringComparer.Ordinal)
            : [];

    [GeneratedRegex(@"\b(?:INSERT\s+INTO|MERGE)\s+\[(?<schema>\w+)\]\.\[(?<table>\w+)\]", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Insert();
}
