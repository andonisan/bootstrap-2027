using System.Net;
using System.Text.Json;
using Polly;
using Polly.Retry;

namespace Bootstrap.ChaosTests;

internal static class Problems
{
    // Asks again every second, for up to a minute, until the answer is 200.
    private static readonly ResiliencePipeline<HttpResponseMessage> UntilOk = new ResiliencePipelineBuilder<HttpResponseMessage>()
        .AddRetry(new RetryStrategyOptions<HttpResponseMessage>
        {
            ShouldHandle = args => ValueTask.FromResult(args.Outcome.Result?.StatusCode != HttpStatusCode.OK),
            MaxRetryAttempts = 60,
            Delay = TimeSpan.FromSeconds(1),
            BackoffType = DelayBackoffType.Constant,
        })
        .Build();

    public static async Task<HttpResponseMessage> GetUntilOkAsync(this HttpClient client, string path) =>
        await UntilOk.ExecuteAsync(
            async token => await client.GetAsync(new Uri(path, UriKind.Relative), token),
            TestContext.Current.CancellationToken);

    public static async Task<JsonElement> AssertProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(status == response.StatusCode, $"expected {status}, got {response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.DoesNotContain("   at ", body, StringComparison.Ordinal);
        return JsonDocument.Parse(body).RootElement.Clone();
    }

    public static async Task<(HttpResponseMessage Response, TimeSpan Elapsed)> TimedGetAsync(this HttpClient client, string path)
    {
        var started = TimeProvider.System.GetTimestamp();
        var response = await client.GetAsync(new Uri(path, UriKind.Relative), TestContext.Current.CancellationToken);
        return (response, TimeProvider.System.GetElapsedTime(started));
    }
}
