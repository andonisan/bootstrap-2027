using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Npgsql;
using Polly;
using Polly.Retry;

namespace Bootstrap.ChaosTests;

public sealed record OutboxRow(Guid Id, int Attempts, DateTimeOffset? ProcessedAt, DateTimeOffset? FailedAt, string? LastError);

internal static class Outbox
{
    private const string Completed = "Bootstrap.Modules.Todos.Contracts.Completion";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Created(Guid Id);

    public static string NewAddress(string name) => $"{name}-{Guid.NewGuid():N}"[..20] + "@example.test";

    public static async Task<(Guid List, Guid Item)> AssignedItemAsync(this ChaosApp chaos, string title, string address)
    {
        var list = await chaos.Api.PostAsJsonAsync("/api/lists", new { name = $"Chaos {Guid.NewGuid():N}"[..30] }, Ct);
        Assert.Equal(HttpStatusCode.Created, list.StatusCode);
        var listId = (await list.Content.ReadFromJsonAsync<Created>(Ct))!.Id;
        var item = await chaos.Api.PostAsJsonAsync($"/api/lists/{listId}/items", new { title, assignee = address }, Ct);
        Assert.Equal(HttpStatusCode.Created, item.StatusCode);
        await chaos.MailsAsync(address, $"Assigned to you: {title}", count => count > 0);
        return (listId, (await item.Content.ReadFromJsonAsync<Created>(Ct))!.Id);
    }

    public static async Task<(HttpResponseMessage Response, TimeSpan Elapsed)> CompleteAsync(this ChaosApp chaos, Guid list, Guid item)
    {
        var started = TimeProvider.System.GetTimestamp();
        var response = await chaos.Api.PostAsync(new Uri($"/api/lists/{list}/items/{item}/complete", UriKind.Relative), null, Ct);
        return (response, TimeProvider.System.GetElapsedTime(started));
    }

    public static Task<OutboxRow> CompletedRowAsync(this ChaosApp chaos, Guid item, Func<OutboxRow, bool> until) =>
        chaos.RowAsync(""" "Type" = @type AND "Payload"->>'itemId' = @item """, [new("type", Completed), new("item", item.ToString())], until);

    public static Task<OutboxRow> RowAsync(this ChaosApp chaos, Guid id, Func<OutboxRow, bool> until) =>
        chaos.RowAsync(""" "Id" = @id """, [new("id", id)], until);

    private static async Task<OutboxRow> RowAsync(this ChaosApp chaos, string where, NpgsqlParameter[] parameters, Func<OutboxRow, bool> until)
    {
        OutboxRow? row = null;
        var found = await Eventually(async token =>
        {
            await using var sql = new NpgsqlConnection(chaos.Database);
            await sql.OpenAsync(token);
            await using var command = new NpgsqlCommand($"""SELECT "Id", "Attempts", "ProcessedAt", "FailedAt", "LastError" FROM todos."OutboxMessages" WHERE {where}""", sql);
            command.Parameters.AddRange(parameters.Select(parameter => new NpgsqlParameter(parameter.ParameterName, parameter.Value)).ToArray());
            await using var reader = await command.ExecuteReaderAsync(token);
            if (!await reader.ReadAsync(token))
                return false;
            row = new OutboxRow(
                reader.GetGuid(0), reader.GetInt32(1),
                await NullableAsync<DateTimeOffset>(reader, 2, token),
                await NullableAsync<DateTimeOffset>(reader, 3, token),
                await reader.IsDBNullAsync(4, token) ? null : reader.GetString(4));
            return until(row);
        });
        return found ? row! : throw new TimeoutException($"The outbox row ({where}) did not get there within {Patience}; last seen: {row}");
    }

    public static async Task<Guid> WriteRowAsync(this ChaosApp chaos, string type, string payload)
    {
        var id = Guid.NewGuid();
        await using var sql = new NpgsqlConnection(chaos.Database);
        await sql.OpenAsync(Ct);
        await using var command = new NpgsqlCommand(
            """INSERT INTO todos."OutboxMessages" ("Id", "Type", "Payload", "OccurredAt", "Attempts", "NextAttemptAt") VALUES (@id, @type, @payload::jsonb, @at, 0, @at)""", sql);
        command.Parameters.AddWithValue("id", id);
        command.Parameters.AddWithValue("type", type);
        command.Parameters.AddWithValue("payload", payload);
        command.Parameters.AddWithValue("at", TimeProvider.System.GetUtcNow().AddSeconds(-1));
        await command.ExecuteNonQueryAsync(Ct);
        return id;
    }

    public static async Task<int> MailsAsync(this ChaosApp chaos, string address, string subject, Func<int, bool> until)
    {
        var count = -1;
        var query = Uri.EscapeDataString($"to:\"{address}\"");
        var found = await Eventually(async token =>
        {
            var result = await chaos.Mailpit.GetFromJsonAsync<SearchResult>(new Uri($"/api/v1/search?query={query}", UriKind.Relative), token);
            count = result!.Messages.Count(message => message.Subject == subject);
            return until(count);
        });
        return found ? count : throw new TimeoutException($"Mailpit did not get to the expected count of \"{subject}\" for {address} within {Patience}; last count: {count}");
    }

    private static async Task<bool> Eventually(Func<CancellationToken, ValueTask<bool>> check)
    {
        var pipeline = new ResiliencePipelineBuilder<bool>()
            .AddRetry(new RetryStrategyOptions<bool>
            {
                ShouldHandle = args => ValueTask.FromResult(args.Outcome.Exception is not null and not OperationCanceledException || args.Outcome.Result is false),
                MaxRetryAttempts = (int)(Patience / Interval),
                Delay = Interval,
                BackoffType = DelayBackoffType.Constant,
            })
            .Build();
        return await pipeline.ExecuteAsync(check, Ct);
    }

    private static async Task<T?> NullableAsync<T>(NpgsqlDataReader reader, int column, CancellationToken cancellationToken)
        where T : struct =>
        await reader.IsDBNullAsync(column, cancellationToken) ? null : await reader.GetFieldValueAsync<T>(column, cancellationToken);

    private sealed record SearchResult([property: JsonPropertyName("messages")] Message[] Messages);

    private sealed record Message([property: JsonPropertyName("Subject")] string Subject);
}
