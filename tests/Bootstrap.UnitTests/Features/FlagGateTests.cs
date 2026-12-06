using System.Net;
using System.Security.Claims;
using Bootstrap.BuildingBlocks.Authorization;
using System.Text;
using Bootstrap.BuildingBlocks.Features;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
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
        app.Use((context, next) =>
        {
            if (context.Request.Headers["X-User"] is [{ } id, ..])
                context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(UserClaims.Id, id), .. context.Request.Headers["X-Role"].Select(role => new Claim(UserClaims.Role, role!))], "test"));
            return next(context);
        });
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

    private static (string, string)[] Targeted(params (string Key, string Value)[] audience) =>
        [("FeatureManagement:reports:EnabledFor:0:Name", "Microsoft.Targeting"), .. audience.Select(a => ($"FeatureManagement:reports:EnabledFor:0:Parameters:Audience:{a.Key}", a.Value))];

    private static async Task<string> FeaturesAsync(WebApplication app, string? user = null, params string[] roles)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/api/features", UriKind.Relative));
        if (user is not null)
            request.Headers.Add("X-User", user);
        foreach (var role in roles)
            request.Headers.Add("X-Role", role);
        var response = await app.GetTestClient().SendAsync(request, Ct);
        return await response.Content.ReadAsStringAsync(Ct);
    }

    [Fact]
    public async Task A_flag_on_for_some_users_is_on_for_them_by_the_id_of_their_session_and_off_for_the_rest()
    {
        await using var app = await StartAsync(Targeted(("Users:0", "user-1")));

        Assert.Equal("""["reports"]""", await FeaturesAsync(app, "user-1"));
        Assert.Equal("[]", await FeaturesAsync(app, "user-2"));
        Assert.Equal("[]", await FeaturesAsync(app));
    }

    [Fact]
    public async Task A_flag_on_for_a_role_is_on_for_everyone_with_it()
    {
        await using var app = await StartAsync(Targeted(("Groups:0:Name", Roles.Admin), ("Groups:0:RolloutPercentage", "100")));

        Assert.Equal("""["reports"]""", await FeaturesAsync(app, "user-2", Roles.Member, Roles.Admin));
        Assert.Equal("[]", await FeaturesAsync(app, "user-2", Roles.Member));
    }

    [Fact]
    public async Task A_flag_on_for_a_share_of_everyone_gives_each_user_the_same_answer_every_time()
    {
        await using var app = await StartAsync(Targeted(("DefaultRolloutPercentage", "50")));

        var users = Enumerable.Range(0, 40).Select(i => $"user-{i}").ToArray();
        var first = new List<string>();
        foreach (var user in users)
            first.Add(await FeaturesAsync(app, user));
        var again = new List<string>();
        foreach (var user in users)
            again.Add(await FeaturesAsync(app, user));

        Assert.Equal(first, again);
        Assert.Contains("""["reports"]""", first);
        Assert.Contains("[]", first);
    }

    [Fact]
    public void The_kill_switch_reads_true_for_its_flag_only()
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{KillSwitch.Section}:reports"] = "true",
            [$"{KillSwitch.Section}:export"] = "false",
        }).Build();

        Assert.True(KillSwitch.IsOn(configuration, Reports));
        Assert.False(KillSwitch.IsOn(configuration, Export));
        Assert.False(KillSwitch.IsOn(configuration, Unknown));
    }

    [Fact]
    public async Task The_caller_is_the_opaque_id_of_the_session_or_nobody()
    {
        var accessor = new HttpContextAccessor();
        var caller = new SessionCaller(accessor);
        var targeting = new SessionTargeting(accessor);

        Assert.Null(caller.UserId);
        Assert.Null(await targeting.GetContextAsync());

        accessor.HttpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(UserClaims.Id, "user-1"), new Claim(UserClaims.Role, Roles.Admin)], "test")),
        };

        Assert.Equal("user-1", caller.UserId);
        var context = await targeting.GetContextAsync();
        Assert.Equal("user-1", context?.UserId);
        Assert.Equal([Roles.Admin], context?.Groups);
    }

    /// <summary>A problem body without its traceId, which differs on every request.</summary>
    private static string Problem(string json)
    {
        using var document = System.Text.Json.JsonDocument.Parse(json);
        return string.Join(';', document.RootElement.EnumerateObject().Where(p => p.Name != "traceId").Select(p => $"{p.Name}={p.Value}"));
    }

    private sealed record Report(string Name);
}
