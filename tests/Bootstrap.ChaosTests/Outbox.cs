using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Data.SqlClient;
using Polly;
using Polly.Retry;

namespace Bootstrap.ChaosTests;

/// <summary>An outbox row as the dispatcher left it.</summary>
public sealed record OutboxRow(Guid Id, int Attempts, DateTimeOffset? ProcessedAt, DateTimeOffset? FailedAt, string? LastError);

/// <summary>Drives Todos through its API and reads what Notifications did: the Todos outbox in SQL Server and the mail in Mailpit.</summary>
internal static class Outbox
{
    private const string Completed = "Bootstrap.Modules.Todos.Contracts.TodoItemCompleted";
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(250);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Created(Guid Id);

    public static string NewAddress(string name) => $"{name}-{Guid.NewGuid():N}"[..20] + "@example.test";

    /// <summary>A new list with one item assigned to the address; waits for the assignment mail, so the dispatcher is idle after.</summary>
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

    /// <summary>The TodoItemCompleted row of the item, once it matches; fails after a minute.</summary>
    public static Task<OutboxRow> CompletedRowAsync(this ChaosApp chaos, Guid item, Func<OutboxRow, bool> until) =>
        chaos.RowAsync("Type = @type AND Payload LIKE @item", [new("@type", Completed), new("@item", $"%{item}%")], until);

    public static Task<OutboxRow> RowAsync(this ChaosApp chaos, Guid id, Func<OutboxRow, bool> until) =>
        chaos.RowAsync("Id = @id", [new("@id", id)], until);

    private static async Task<OutboxRow> RowAsync(this ChaosApp chaos, string where, SqlParameter[] parameters, Func<OutboxRow, bool> until)
    {
        OutboxRow? row = null;
        var found = await Eventually(async token =>
        {
            await using var sql = new SqlConnection(chaos.Database);
            await sql.OpenAsync(token);
            await using var command = new SqlCommand($"SELECT Id, Attempts, ProcessedAt, FailedAt, LastError FROM todos.OutboxMessages WHERE {where}", sql);
            command.Parameters.AddRange(parameters.Select(parameter => new SqlParameter(parameter.ParameterName, parameter.Value)).ToArray());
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

    /// <summary>Writes a row straight into the Todos outbox, as a bug or a bad deploy could, and returns its id.</summary>
    public static async Task<Guid> WriteRowAsync(this ChaosApp chaos, string type, string payload)
    {
        var id = Guid.NewGuid();
        await using var sql = new SqlConnection(chaos.Database);
        await sql.OpenAsync(Ct);
        await using var command = new SqlCommand(
            "INSERT INTO todos.OutboxMessages (Id, Type, Payload, OccurredAt, Attempts, NextAttemptAt) VALUES (@id, @type, @payload, @at, 0, @at)", sql);
        command.Parameters.AddWithValue("@id", id);
        command.Parameters.AddWithValue("@type", type);
        command.Parameters.AddWithValue("@payload", payload);
        command.Parameters.AddWithValue("@at", DateTimeOffset.UtcNow.AddSeconds(-1));
        await command.ExecuteNonQueryAsync(Ct);
        return id;
    }

    /// <summary>The mail with the subject that Mailpit has for the address, once the count matches; fails after a minute.</summary>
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

    // Asks again every 250 ms, for up to a minute, until the check is true; an exception (SQL Server restarting) counts as false.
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

    private static async Task<T?> NullableAsync<T>(SqlDataReader reader, int column, CancellationToken cancellationToken)
        where T : struct =>
        await reader.IsDBNullAsync(column, cancellationToken) ? null : await reader.GetFieldValueAsync<T>(column, cancellationToken);

    private sealed record SearchResult([property: JsonPropertyName("messages")] Message[] Messages);

    private sealed record Message([property: JsonPropertyName("Subject")] string Subject);
}
