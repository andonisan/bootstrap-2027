using System.Text.Json;
using Bootstrap.BuildingBlocks.Http;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Timeouts;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class RequestTimeoutTests
{
    [Theory]
    [InlineData(null, 10)]
    [InlineData("3", 3)]
    public void The_default_policy_times_out_with_a_503(string? seconds, int expected)
    {
        var builder = WebApplication.CreateBuilder();
        if (seconds is not null)
            builder.Configuration[RequestTimeoutExtensions.SecondsKey] = seconds;

        builder.AddRequestTimeout();

        using var services = builder.Services.BuildServiceProvider();
        var policy = services.GetRequiredService<IOptions<RequestTimeoutOptions>>().Value.DefaultPolicy!;
        Assert.Equal(TimeSpan.FromSeconds(expected), policy.Timeout);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, policy.TimeoutStatusCode);
        Assert.NotNull(policy.WriteTimeoutResponse);
    }

    [Fact]
    public async Task The_timeout_response_is_a_problem_with_retry_after()
    {
        var services = new ServiceCollection().AddLogging().AddProblemDetails().BuildServiceProvider();
        await using var _ = services;
        var context = new DefaultHttpContext { RequestServices = services, Response = { Body = new MemoryStream(), StatusCode = StatusCodes.Status503ServiceUnavailable } };

        await RequestTimeoutExtensions.WriteTimeoutAsync(context, TimeSpan.FromSeconds(10));

        Assert.Equal("5", context.Response.Headers.RetryAfter.ToString());
        context.Response.Body.Position = 0;
        using var problem = await JsonDocument.ParseAsync(context.Response.Body, cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(RequestTimeoutExtensions.ProblemType, problem.RootElement.GetProperty("type").GetString());
        Assert.Equal(503, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Contains("10 seconds", problem.RootElement.GetProperty("title").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_exception_after_the_timeout_fired_is_reported_as_the_timeout()
    {
        using var timedOut = new CancellationTokenSource();
        await timedOut.CancelAsync();
        var context = WithTimeout(timedOut.Token);
        var cause = new InvalidOperationException("login cut short");

        var reported = await Assert.ThrowsAsync<OperationCanceledException>(() =>
            RequestTimeoutExtensions.ReportAsTimeoutAsync(context, _ => throw cause));

        Assert.Same(cause, reported.InnerException);
        Assert.Equal(timedOut.Token, reported.CancellationToken);
    }

    [Fact]
    public async Task An_exception_before_the_timeout_stays_what_it_is()
    {
        var context = WithTimeout(CancellationToken.None);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            RequestTimeoutExtensions.ReportAsTimeoutAsync(context, _ => throw new InvalidOperationException()));
        await RequestTimeoutExtensions.ReportAsTimeoutAsync(new DefaultHttpContext(), _ => Task.CompletedTask);
    }

    private static DefaultHttpContext WithTimeout(CancellationToken token)
    {
        var context = new DefaultHttpContext();
        context.Features.Set<IHttpRequestTimeoutFeature>(new TimeoutFeature(token));
        return context;
    }

    private sealed class TimeoutFeature(CancellationToken token) : IHttpRequestTimeoutFeature
    {
        public CancellationToken RequestTimeoutToken => token;

        public void DisableTimeout()
        {
            // Nothing to disable: the token is the test's.
        }
    }
}
