using System.Diagnostics;
using Bootstrap.BuildingBlocks.Http;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class ProblemDetailsTests
{
    private static ProblemDetailsContext Context(string? type = null)
    {
        var http = new DefaultHttpContext { TraceIdentifier = "request-1" };
        http.Request.PathBase = "/base";
        http.Request.Path = "/api/lists/1";
        return new ProblemDetailsContext { HttpContext = http, ProblemDetails = new ProblemDetails { Type = type } };
    }

    [Fact]
    public void A_problem_names_the_path_and_the_trace_it_belongs_to()
    {
        using var activity = new Activity("request").SetIdFormat(ActivityIdFormat.W3C).Start();
        var context = Context();

        ProblemDetailsExtensions.AddTrace(context);

        Assert.Equal("/base/api/lists/1", context.ProblemDetails.Instance);
        Assert.Equal(activity.TraceId.ToHexString(), context.ProblemDetails.Extensions[ProblemDetailsExtensions.TraceIdKey]);
    }

    [Fact]
    public void Without_a_trace_the_request_id_stands_in_and_an_instance_already_set_stays()
    {
        Assert.Null(Activity.Current);
        var context = Context();
        context.ProblemDetails.Instance = "/elsewhere";

        ProblemDetailsExtensions.AddTrace(context);

        Assert.Equal("/elsewhere", context.ProblemDetails.Instance);
        Assert.Equal("request-1", context.ProblemDetails.Extensions[ProblemDetailsExtensions.TraceIdKey]);
    }

    [Theory]
    [InlineData("urn:bootstrap:rule:list.full")]
    [InlineData("urn:bootstrap:conflict:list.changed")]
    [InlineData(null)]
    public void The_registered_customization_traces_every_problem(string? type)
    {
        using var services = new ServiceCollection().AddLogging().AddMetrics().AddTracedProblemDetails().BuildServiceProvider();
        var context = Context(type);

        services.GetRequiredService<IOptions<ProblemDetailsOptions>>().Value.CustomizeProblemDetails!(context);

        Assert.Equal("request-1", context.ProblemDetails.Extensions[ProblemDetailsExtensions.TraceIdKey]);
    }
}
