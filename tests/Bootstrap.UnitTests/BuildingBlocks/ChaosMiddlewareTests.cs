using Bootstrap.BuildingBlocks.Chaos;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class ChaosMiddlewareTests
{
    private readonly ChaosSwitch _chaos = new();
    private int _calls;

    [Fact]
    public void The_switch_starts_off()
    {
        Assert.Equal(ChaosState.Off, _chaos.State);
        Assert.Equal(ChaosFault.None, ChaosState.Off.Fault);
    }

    [Fact]
    public async Task With_no_fault_the_request_runs()
    {
        await InvokeAsync("/api/lists");

        Assert.Equal(1, _calls);
    }

    [Fact]
    public async Task Errors_throw_before_the_endpoint_runs()
    {
        _chaos.Set(new ChaosState(ChaosFault.Errors, 0));

        await Assert.ThrowsAsync<ChaosException>(() => InvokeAsync("/api/lists"));
        Assert.Equal(0, _calls);
    }

    [Fact]
    public async Task Latency_delays_the_request_and_then_runs_it()
    {
        _chaos.Set(new ChaosState(ChaosFault.Latency, 20));
        var started = TimeProvider.System.GetTimestamp();

        await InvokeAsync("/api/lists");

        Assert.Equal(1, _calls);
        Assert.True(TimeProvider.System.GetElapsedTime(started) >= TimeSpan.FromMilliseconds(15));
    }

    [Theory]
    [InlineData("/health")]
    [InlineData("/_chaos/off")]
    [InlineData("/apis")]
    public async Task Paths_outside_api_are_never_faulted(string path)
    {
        _chaos.Set(new ChaosState(ChaosFault.Errors, 0));

        await InvokeAsync(path);

        Assert.Equal(1, _calls);
    }

    [Fact]
    public void A_chaos_exception_says_it_was_on_purpose()
    {
        Assert.Contains("on purpose", new ChaosException().Message, StringComparison.Ordinal);
        Assert.Equal("x", new ChaosException("x").Message);
        var inner = new InvalidOperationException();
        Assert.Same(inner, new ChaosException("x", inner).InnerException);
    }

    private Task InvokeAsync(string path)
    {
        var middleware = new ChaosMiddleware(_ => { _calls++; return Task.CompletedTask; }, _chaos, TimeProvider.System, NullLogger<ChaosMiddleware>.Instance);
        return middleware.InvokeAsync(new DefaultHttpContext { Request = { Path = path } });
    }
}
