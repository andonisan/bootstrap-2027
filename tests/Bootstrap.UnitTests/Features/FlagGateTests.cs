using System.Net;
using System.Text;
using Bootstrap.BuildingBlocks.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.UnitTests.Features;

public sealed class FlagGateTests
{
    private static readonly FeatureFlag Reports = new("reports", "A report.", "Todos", new DateOnly(2027, 1, 1));
    private static readonly FeatureFlag Export = new("export", "An export.", "Todos", new DateOnly(2027, 1, 1));
    private static readonly FeatureFlag Unknown = new("unknown", "Not in the catalog.", "Todos", new DateOnly(2027, 1, 1));

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static async Task<WebApplication> StartAsync(params (string Key, string Value)[] settings)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        foreach (var (key, value) in settings)
            builder.Configuration[key] = value;
        builder.Services.AddProblemDetails();
        builder.AddFeatureFlags();
        builder.Services.AddFeatureFlag(Reports).AddFeatureFlag(Export);
        var app = builder.Build();
        app.UseStatusCodePages();
        app.MapFeatureFlags();
        app.MapPost("/reports", (Report report) => TypedResults.Ok(report.Name)).RequireFlag(Reports);
        await app.StartAsync(Ct);
        return app;
    }

    private static Task<HttpResponseMessage> PostAsync(WebApplication app, string body) =>
        app.GetTestClient().PostAsync(new Uri("/reports", UriKind.Relative), new StringContent(body, Encoding.UTF8, "application/json"), Ct);

    private static ValueTask<bool> IsOnAsync(WebApplication app, FeatureFlag flag) =>
        app.Services.GetRequiredService<IFlagGate>().IsOnAsync(flag, Ct);

    [Fact]
    public async Task A_flag_with_no_state_is_off()
    {
        await using var app = await StartAsync();

        Assert.False(await IsOnAsync(app, Reports));
        Assert.Empty(await app.Services.GetRequiredService<IFlagGate>().OnAsync(Ct));
    }

    [Fact]
    public async Task A_flag_is_on_when_its_state_says_so()
    {
        await using var app = await StartAsync(("FeatureManagement:reports", "true"));

        Assert.True(await IsOnAsync(app, Reports));
        Assert.False(await IsOnAsync(app, Export));
    }

    [Fact]
    public async Task The_kill_switch_wins_over_the_state()
    {
        await using var app = await StartAsync(("FeatureManagement:reports", "true"), ($"{FlagGate.ForceOffSection}:reports", "true"));

        Assert.False(await IsOnAsync(app, Reports));
    }

    [Fact]
    public async Task A_state_that_cannot_be_read_is_off()
    {
        await using var app = await StartAsync(("FeatureManagement:reports:EnabledFor:0:Name", "NoSuchFilter"));

        Assert.False(await IsOnAsync(app, Reports));
    }

    [Fact]
    public async Task A_flag_outside_the_catalog_is_off_whatever_the_configuration_says()
    {
        await using var app = await StartAsync(("FeatureManagement:unknown", "true"));

        Assert.False(await IsOnAsync(app, Unknown));
    }

    [Fact]
    public async Task The_features_endpoint_lists_the_flags_that_are_on_in_order()
    {
        await using var app = await StartAsync(("FeatureManagement:reports", "true"), ("FeatureManagement:export", "true"), ("FeatureManagement:unknown", "true"));

        var body = await app.GetTestClient().GetStringAsync(new Uri("/api/features", UriKind.Relative), Ct);

        Assert.Equal("""["export","reports"]""", body);
    }

    [Fact]
    public async Task An_endpoint_behind_a_flag_that_is_on_answers()
    {
        await using var app = await StartAsync(("FeatureManagement:reports", "true"));

        var response = await PostAsync(app, """{"name":"Weekly"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_endpoint_behind_a_flag_that_is_off_answers_like_a_route_that_does_not_exist()
    {
        await using var app = await StartAsync();

        var hidden = await PostAsync(app, """{"name":"Weekly"}""");
        var missing = await app.GetTestClient().PostAsync(new Uri("/nowhere", UriKind.Relative), new StringContent("{}", Encoding.UTF8, "application/json"), Ct);

        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(missing.StatusCode, hidden.StatusCode);
        Assert.Equal(missing.Content.Headers.ContentType, hidden.Content.Headers.ContentType);
        Assert.Equal(Problem(await missing.Content.ReadAsStringAsync(Ct)), Problem(await hidden.Content.ReadAsStringAsync(Ct)));
    }

    [Fact]
    public async Task The_flag_is_checked_before_the_body_is_read()
    {
        await using var app = await StartAsync();

        var response = await PostAsync(app, "not json");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    /// <summary>A problem body without its traceId, which differs on every request.</summary>
    private static string Problem(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return string.Join(';', document.RootElement.EnumerateObject().Where(p => p.Name != "traceId").Select(p => $"{p.Name}={p.Value}"));
    }

    private sealed record Report(string Name);
}
