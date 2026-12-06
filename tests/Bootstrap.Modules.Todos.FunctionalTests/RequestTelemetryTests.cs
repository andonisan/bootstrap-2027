using System.Diagnostics;
using Bootstrap.BuildingBlocks.Authorization;
using Bootstrap.Server.Auth;
using Bootstrap.Testing;

namespace Bootstrap.Modules.Todos.FunctionalTests;

public sealed class RequestTelemetryTests(ApiFixture api)
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(10);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task The_request_span_and_the_log_scope_carry_the_users_opaque_id()
    {
        var userId = Guid.NewGuid().ToString("N");
        var missing = $"/api/lists/{Guid.NewGuid()}";

        await api.CreateClient().SignedInAs(Roles.Member, userId).GetAsync(new Uri(missing, UriKind.Relative), Ct);

        var span = await api.Telemetry.SpanAsync(span => span.Kind == ActivityKind.Server && Equals(span.GetTagItem("url.path"), missing), Wait, Ct);
        Assert.Equal(userId, span.GetTagItem(RequestGuards.UserIdTag));
        Assert.Contains(api.Telemetry.Logs, log => log.TraceId == span.TraceId && Equals(log.Scopes.GetValueOrDefault(RequestGuards.UserIdTag), userId));
    }

    [Fact]
    public async Task The_http_log_writes_the_cookie_and_the_authorization_header_as_redacted()
    {
        var path = $"/api/lists/{Guid.NewGuid()}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Cookie", "__Host-bootstrap=a-session-key");
        request.Headers.Add("Authorization", "Bearer a-token");

        await api.CreateClient().SignedInAs(Roles.Member).SendAsync(request, Ct);

        await api.Telemetry.SpanAsync(span => span.Kind == ActivityKind.Server && Equals(span.GetTagItem("url.path"), path), Wait, Ct);
        var log = Assert.Single(api.Telemetry.Logs, log => log.Attributes.GetValueOrDefault("Path")?.ToString() == path);
        Assert.Equal("[Redacted]", log.Attributes["Cookie"]);
        Assert.Equal("[Redacted]", log.Attributes["Authorization"]);
        Assert.DoesNotContain(log.Attributes.Values, value => value?.ToString()?.Contains("a-session-key", StringComparison.Ordinal) == true);
        Assert.DoesNotContain(log.Attributes.Values, value => value?.ToString()?.Contains("a-token", StringComparison.Ordinal) == true);
    }
}
