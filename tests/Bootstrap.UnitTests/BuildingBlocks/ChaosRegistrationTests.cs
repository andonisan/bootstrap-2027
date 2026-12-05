using System.Net;
using System.Net.Http.Json;
using Bootstrap.BuildingBlocks.Chaos;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class ChaosRegistrationTests
{
    [Theory]
    [InlineData("Development", "true", true)]
    [InlineData("Development", null, false)]
    [InlineData("Development", "false", false)]
    [InlineData("Staging", "true", false)]
    [InlineData("Production", "true", false)]
    public async Task Chaos_exists_only_in_development_with_the_flag(string environment, string? enabled, bool expected)
    {
        await using var app = await StartAsync(environment, enabled);

        Assert.Equal(expected, app.Services.GetService<ChaosSwitch>() is not null);
        var response = await app.GetTestClient().GetAsync(new Uri(ChaosExtensions.Path, UriKind.Relative), TestContext.Current.CancellationToken);
        Assert.Equal(expected ? HttpStatusCode.OK : HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task The_endpoints_switch_the_fault()
    {
        await using var app = await StartAsync("Development", "true");
        var client = app.GetTestClient();
        var chaos = app.Services.GetRequiredService<ChaosSwitch>();
        var ct = TestContext.Current.CancellationToken;

        await client.PostAsJsonAsync("/_chaos/latency", new { milliseconds = 250 }, ct);
        Assert.Equal(new ChaosState(ChaosFault.Latency, 250), chaos.State);

        await client.PostAsync(new Uri("/_chaos/errors", UriKind.Relative), content: null, ct);
        Assert.Equal(ChaosFault.Errors, chaos.State.Fault);

        await client.PostAsync(new Uri("/_chaos/off", UriKind.Relative), content: null, ct);
        Assert.Equal(ChaosState.Off, chaos.State);
    }

    [Fact]
    public async Task A_latency_out_of_range_is_a_validation_problem()
    {
        await using var app = await StartAsync("Development", "true");

        var response = await app.GetTestClient().PostAsJsonAsync("/_chaos/latency", new { milliseconds = 0 }, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(ChaosState.Off, app.Services.GetRequiredService<ChaosSwitch>().State);
    }

    private static async Task<WebApplication> StartAsync(string environment, string? enabled)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        if (enabled is not null)
            builder.Configuration[ChaosExtensions.EnabledKey] = enabled;
        builder.Services.AddProblemDetails();
        builder.AddChaos();

        var app = builder.Build();
        app.UseChaos();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }
}
