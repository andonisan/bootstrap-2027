using System.Net;
using Aspire.Hosting;
using Bootstrap.AppHost;

namespace Bootstrap.ChaosTests;

public sealed class ApiFaultTests(ChaosApp chaos) : IAsyncLifetime
{
    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await chaos.RunAsync("api", Chaos.OffCommand);

    [Fact]
    public async Task Latency_slows_every_api_request_but_not_the_health_check()
    {
        await chaos.RunAsync("api", Chaos.LatencyCommand, Milliseconds(1500));

        var (lists, elapsed) = await chaos.Api.TimedGetAsync("/api/lists");
        var (health, _) = await chaos.Api.TimedGetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, lists.StatusCode);
        Assert.True(elapsed >= TimeSpan.FromMilliseconds(1400), $"took {elapsed}");
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        await chaos.WaitForApiLogAsync("Chaos fault injected: Latency (1500 ms) on /api/lists", TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task A_hang_longer_than_the_request_timeout_is_a_503_problem_at_the_timeout()
    {
        await chaos.RunAsync("api", Chaos.LatencyCommand, Milliseconds(60_000));

        var (response, elapsed) = await chaos.Api.TimedGetAsync("/api/lists");

        var problem = await Problems.AssertProblemAsync(response, HttpStatusCode.ServiceUnavailable);
        Assert.Equal("urn:bootstrap:timeout", problem.GetProperty("type").GetString());
        Assert.Equal(TimeSpan.FromSeconds(5), response.Headers.RetryAfter?.Delta);
        Assert.InRange(elapsed, TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds - 0.5), TimeSpan.FromSeconds(ChaosApp.RequestTimeoutSeconds + 5));
    }

    [Fact]
    public async Task An_exception_is_a_500_problem_with_a_trace_id_and_no_stack_trace()
    {
        await chaos.RunAsync("api", Chaos.ErrorsCommand);

        var (response, _) = await chaos.Api.TimedGetAsync("/api/lists");
        var (health, _) = await chaos.Api.TimedGetAsync("/health");

        var problem = await Problems.AssertProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.False(string.IsNullOrEmpty(problem.GetProperty("traceId").GetString()));
        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        await chaos.WaitForApiLogAsync("Chaos fault injected: Errors", TimeSpan.FromSeconds(10));
    }

    [Fact]
    public async Task Turning_the_faults_off_restores_the_api()
    {
        await chaos.RunAsync("api", Chaos.ErrorsCommand);
        await chaos.RunAsync("api", Chaos.OffCommand);

        var (response, _) = await chaos.Api.TimedGetAsync("/api/lists");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private static InteractionInputCollection Milliseconds(int value) =>
        new([new InteractionInput { Name = Chaos.MillisecondsArgument, InputType = InputType.Number, Value = value.ToString(System.Globalization.CultureInfo.InvariantCulture) }]);
}
