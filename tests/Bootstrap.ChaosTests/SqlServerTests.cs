using System.Net;
using System.Net.Http.Json;
using Bootstrap.AppHost;

namespace Bootstrap.ChaosTests;

public sealed class SqlServerTests(ChaosApp chaos)
{
    [Fact]
    public async Task While_SQL_Server_is_paused_health_fails_fast_but_a_query_waits_for_the_resume()
    {
        var (warm, _) = await chaos.Api.TimedGetAsync("/api/lists");
        Assert.Equal(HttpStatusCode.OK, warm.StatusCode);

        await chaos.RunAsync("sql", Chaos.PauseCommand);
        Task<(HttpResponseMessage Response, TimeSpan Elapsed)> query;
        try
        {
            query = chaos.Api.TimedGetAsync("/api/lists");
            var (health, healthElapsed) = await chaos.Api.TimedGetAsync("/health");

            Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
            Assert.True(healthElapsed < TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds + 5), $"health took {healthElapsed}");
            // The known limit (docs/chaos.md): SqlClient ignores the cancellation of a read on an open connection to a frozen server.
            // If the query finishes while SQL Server is paused, SqlClient honours the timeout now: update docs/chaos.md.
            await Assert.ThrowsAsync<TimeoutException>(() => query.WaitAsync(TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds + 5), TestContext.Current.CancellationToken));
        }
        finally
        {
            await chaos.RunAsync("sql", Chaos.ResumeCommand);
        }

        var (late, _) = await query.WaitAsync(TimeSpan.FromSeconds(60), TestContext.Current.CancellationToken);
        var problem = await Problems.AssertProblemAsync(late, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("urn:bootstrap:timeout", problem.GetProperty("type").GetString());
        Assert.Equal(HttpStatusCode.OK, (await chaos.Api.GetUntilOkAsync("/api/lists")).StatusCode);
    }

    [Fact]
    public async Task While_SQL_Server_is_stopped_the_api_answers_503_at_the_timeout_and_recovers_after_start()
    {
        var (warm, _) = await chaos.Api.TimedGetAsync("/api/lists");
        Assert.Equal(HttpStatusCode.OK, warm.StatusCode);

        await chaos.RunAsync("sql", Aspire.Hosting.ApplicationModel.KnownResourceCommands.StopCommand);
        try
        {
            var (lists, elapsed) = await chaos.Api.TimedGetAsync("/api/lists");
            var (health, _) = await chaos.Api.TimedGetAsync("/health");

            var problem = await Problems.AssertProblemAsync(lists, HttpStatusCode.ServiceUnavailable);
            Assert.Equal("urn:bootstrap:timeout", problem.GetProperty("type").GetString());
            Assert.True(elapsed < TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds + ChaosApp.ConnectTimeoutSeconds + 5), $"took {elapsed}");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, health.StatusCode);
        }
        finally
        {
            await chaos.RunAsync("sql", Aspire.Hosting.ApplicationModel.KnownResourceCommands.StartCommand);
        }

        Assert.Equal(HttpStatusCode.OK, (await chaos.Api.GetUntilOkAsync("/api/lists")).StatusCode);
        var created = await chaos.Api.PostAsJsonAsync("/api/lists", new { name = "After the stop" }, TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    [Fact]
    public void The_dashboard_lists_the_chaos_commands_with_a_description()
    {
        foreach (var (resource, commands) in new[]
        {
            ("sql", new[] { Chaos.PauseCommand, Chaos.ResumeCommand }),
            ("mailpit", new[] { Chaos.PauseCommand, Chaos.ResumeCommand }),
            ("api", new[] { Chaos.LatencyCommand, Chaos.ErrorsCommand, Chaos.OffCommand }),
        })
        {
            Assert.True(chaos.App.ResourceNotifications.TryGetCurrentState(resource, out var state), resource);
            foreach (var name in commands)
            {
                var command = Assert.Single(state.Snapshot.Commands, snapshot => snapshot.Name == name);
                Assert.StartsWith("Chaos: ", command.DisplayName, StringComparison.Ordinal);
                Assert.False(string.IsNullOrWhiteSpace(command.DisplayDescription), name);
            }
        }
    }
}
