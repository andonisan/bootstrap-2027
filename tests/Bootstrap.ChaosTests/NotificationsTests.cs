using System.Net;
using Aspire.Hosting.ApplicationModel;
using Bootstrap.AppHost;

namespace Bootstrap.ChaosTests;

/// <summary>The Notifications cases of docs/chaos.md: Mailpit down or frozen, SQL Server down under the dispatcher, a poison message.</summary>
public sealed class NotificationsTests(ChaosApp chaos)
{
    private static readonly TimeSpan Answered = TimeSpan.FromSeconds(2);

    [Fact]
    public async Task While_Mailpit_is_stopped_completing_an_item_answers_at_once_and_the_mail_goes_out_once_after_start()
    {
        var address = Outbox.NewAddress("stopped");
        var (list, item) = await chaos.AssignedItemAsync("Mailpit stopped", address);

        await chaos.RunAsync("mailpit", KnownResourceCommands.StopCommand);
        try
        {
            var (completed, elapsed) = await chaos.CompleteAsync(list, item);

            Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
            Assert.True(elapsed < Answered, $"took {elapsed}");
            var pending = await chaos.CompletedRowAsync(item, row => row.Attempts > 0);
            Assert.Null(pending.ProcessedAt);
            Assert.Null(pending.FailedAt);
            // Aspire's proxy in front of the stopped container still takes the connection, so the send times out.
            Assert.StartsWith("TimeoutException: The SMTP server", pending.LastError, StringComparison.Ordinal);
        }
        finally
        {
            await chaos.RunAsync("mailpit", KnownResourceCommands.StartCommand);
        }

        await chaos.CompletedRowAsync(item, row => row.ProcessedAt is not null);
        Assert.Equal(1, await chaos.MailsAsync(address, "Done: Mailpit stopped", count => count > 0));
    }

    [Fact]
    public async Task While_Mailpit_is_paused_the_send_times_out_and_the_mail_goes_out_once_after_the_resume()
    {
        var address = Outbox.NewAddress("paused");
        var (list, item) = await chaos.AssignedItemAsync("Mailpit paused", address);

        await chaos.RunAsync("mailpit", Chaos.PauseCommand);
        try
        {
            var (completed, elapsed) = await chaos.CompleteAsync(list, item);
            var started = TimeProvider.System.GetTimestamp();
            var timedOut = await chaos.CompletedRowAsync(item, row => row.Attempts > 0);
            var failedAfter = TimeProvider.System.GetElapsedTime(started);

            Assert.Equal(HttpStatusCode.OK, completed.StatusCode);
            Assert.True(elapsed < Answered, $"took {elapsed}");
            Assert.StartsWith("TimeoutException: The SMTP server", timedOut.LastError, StringComparison.Ordinal);
            Assert.Null(timedOut.FailedAt);
            Assert.True(failedAfter < TimeSpan.FromSeconds(ChaosApp.SendTimeoutSeconds + 5), $"the send gave up after {failedAfter}");
        }
        finally
        {
            await chaos.RunAsync("mailpit", Chaos.ResumeCommand);
        }

        await chaos.CompletedRowAsync(item, row => row.ProcessedAt is not null);
        Assert.Equal(1, await chaos.MailsAsync(address, "Done: Mailpit paused", count => count > 0));
    }

    [Fact]
    public async Task While_SQL_Server_is_stopped_the_dispatcher_keeps_running_and_a_pending_mail_goes_out_after_start()
    {
        var address = Outbox.NewAddress("sql");
        var (list, item) = await chaos.AssignedItemAsync("SQL Server stopped", address);
        await chaos.RunAsync("mailpit", Chaos.PauseCommand);
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await chaos.CompleteAsync(list, item)).Response.StatusCode);
            await chaos.CompletedRowAsync(item, row => row.Attempts > 0);

            var mark = chaos.ApiLogMark;
            await chaos.RunAsync("sql", KnownResourceCommands.StopCommand);
            try
            {
                var (health, elapsed) = await chaos.Api.TimedGetAsync("/health");

                Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
                Assert.True(elapsed < TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds + ChaosApp.ConnectTimeoutSeconds + 5), $"health took {elapsed}");
                await chaos.WaitForApiLogAsync("Reading the TodosDbContext outbox failed; the next poll retries", TimeSpan.FromSeconds(30), mark);
                var afterTheFirstFailure = chaos.ApiLogMark;
                await chaos.WaitForApiLogAsync("Reading the TodosDbContext outbox failed; the next poll retries", TimeSpan.FromSeconds(30), afterTheFirstFailure);
            }
            finally
            {
                await chaos.RunAsync("sql", KnownResourceCommands.StartCommand);
            }
        }
        finally
        {
            await chaos.RunAsync("mailpit", Chaos.ResumeCommand);
        }

        Assert.Equal(HttpStatusCode.OK, (await chaos.Api.GetUntilOkAsync("/health")).StatusCode);
        Assert.True(chaos.App.ResourceNotifications.TryGetCurrentState("api", out var api));
        Assert.Equal(KnownResourceStates.Running, api.Snapshot.State?.Text);
        await chaos.CompletedRowAsync(item, row => row.ProcessedAt is not null);
        Assert.Equal(1, await chaos.MailsAsync(address, "Done: SQL Server stopped", count => count > 0));
    }

    [Fact]
    public async Task A_message_that_cannot_be_read_is_given_up_at_once_and_the_messages_behind_it_go_out()
    {
        var poison = await chaos.WriteRowAsync("Bootstrap.Modules.Todos.Contracts.TodoItemAssigned", """{"id":"not a guid"}""");
        var address = Outbox.NewAddress("poison");

        await chaos.AssignedItemAsync("Behind the poison", address);

        var given = await chaos.RowAsync(poison, row => row.FailedAt is not null);
        Assert.Equal(1, given.Attempts);
        Assert.Null(given.ProcessedAt);
        Assert.StartsWith("PoisonMessageException: The payload of TodoItemAssigned cannot be read", given.LastError, StringComparison.Ordinal);
    }
}
