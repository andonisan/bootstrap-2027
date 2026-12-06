using System.Diagnostics;
using System.Diagnostics.Metrics;
using Bootstrap.BuildingBlocks.Results;
using Bootstrap.BuildingBlocks.UseCases;
using FluentValidation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.UnitTests.BuildingBlocks;

/// <summary>A use case of the tests' own: its handler answers what the test sets in <see cref="Answer"/>.</summary>
[UseCase("tests.ping.send")]
public sealed class SendPing : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints)
    {
        // No route: the tests call the handler through the container.
    }

    public sealed record Command([property: SpanTag("tests.ping.id")] Guid Id, string Text) : ICommand<string>;

    public sealed class Validator : AbstractValidator<Command>
    {
        public Validator()
        {
            RuleFor(command => command.Text).Creates(text => text.Length <= 5 ? (Result<string>)text : new Error.Rule("ping.long", "Too long."));
            RuleFor(command => command.Text).NotEqual("first").WithErrorCode("ping.second");
        }
    }

    public sealed class Answer
    {
        public Func<Command, Result<string>> Give { get; set; } = command => command.Text;

        public int Calls { get; set; }
    }

    public sealed class Handler(Answer answer) : ICommandHandler<Command, string>
    {
        public Task<Result<string>> HandleAsync(Command command, CancellationToken cancellationToken)
        {
            answer.Calls++;
            return Task.FromResult(answer.Give(command));
        }
    }
}

[UseCase("tests.ping.read")]
public sealed class ReadPing : IUseCase
{
    public static void AddRoutes(IEndpointRouteBuilder endpoints)
    {
        // No route: the tests call the handler through the container.
    }

    public sealed record Query : IQuery<string>;

    public sealed class Handler : IQueryHandler<Query, string>
    {
        public Task<Result<string>> HandleAsync(Query query, CancellationToken cancellationToken) => Task.FromResult<Result<string>>(new Error.NotFound("ping.missing", "No ping."));
    }
}

[CollectionDefinition(nameof(UseCaseTests), DisableParallelization = true)]
public sealed class UseCaseCollection;

/// <summary>The decorators every handler gets, read through the listeners the OpenTelemetry pipeline would use.</summary>
[Collection(nameof(UseCaseTests))]
public sealed class UseCaseTests : IDisposable
{
    private readonly SendPing.Answer _answer = new();
    private readonly ServiceProvider _services;
    private readonly List<Activity> _spans = [];
    private readonly List<(double Seconds, Dictionary<string, object?> Labels)> _durations = [];
    private readonly ActivityListener _spanListener;
    private readonly MeterListener _meterListener = new();

    public UseCaseTests()
    {
        _services = new ServiceCollection().AddLogging().AddMetrics().AddSingleton(_answer)
            .AddUseCases(typeof(UseCaseTests).Assembly)
            .BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
        _spanListener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Bootstrap.UnitTests",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = _spans.Add,
        };
        ActivitySource.AddActivityListener(_spanListener);
        _meterListener.InstrumentPublished = (instrument, listener) =>
        {
            if (instrument.Name == UseCaseTelemetry.Duration)
                listener.EnableMeasurementEvents(instrument);
        };
        _meterListener.SetMeasurementEventCallback<double>((_, seconds, tags, _) =>
            _durations.Add((seconds, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value, StringComparer.Ordinal))));
        _meterListener.Start();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Result<string>> SendAsync(string text, Guid? id = null)
    {
        await using var scope = _services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ICommandHandler<SendPing.Command, string>>()
            .HandleAsync(new SendPing.Command(id ?? Guid.NewGuid(), text), Ct);
    }

    [Fact]
    public async Task A_valid_command_reaches_the_handler_inside_a_span_named_after_its_use_case()
    {
        var id = Guid.NewGuid();

        var sent = await SendAsync("hi", id);

        Assert.Equal("hi", sent.OrThrow());
        var span = Assert.Single(_spans);
        Assert.Equal("tests.ping.send", span.DisplayName);
        Assert.Equal(id.ToString(), span.GetTagItem("tests.ping.id"));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
        var (seconds, labels) = Assert.Single(_durations);
        Assert.True(seconds >= 0);
        Assert.Equal(new Dictionary<string, object?>(StringComparer.Ordinal) { ["use_case"] = "tests.ping.send", ["outcome"] = "ok" }, labels);
    }

    [Fact]
    public async Task An_invalid_command_is_answered_with_the_first_failure_and_never_reaches_the_handler()
    {
        var sent = await SendAsync("too long, and first");

        Assert.True(sent is Error error && error == new Error.Validation("ping.long", "Too long.", "Text"));
        Assert.Equal(0, _answer.Calls);
        Assert.Equal("validation", Assert.Single(_durations).Labels["outcome"]);
        var span = Assert.Single(_spans);
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal("ping.long", span.GetTagItem("error.type"));
    }

    [Fact]
    public async Task A_rule_of_FluentValidation_itself_is_answered_with_its_code()
    {
        var sent = await SendAsync("first");

        Assert.True(sent is Error.Validation { Code: "ping.second", Field: "Text" });
    }

    [Theory]
    [InlineData("not_found")]
    [InlineData("conflict")]
    [InlineData("rule")]
    public async Task Each_kind_of_error_is_its_own_outcome(string outcome)
    {
        _answer.Give = _ => outcome switch
        {
            "not_found" => new Error.NotFound("ping.gone", "Gone."),
            "conflict" => new Error.Conflict("ping.changed", "Changed."),
            _ => new Error.Rule("ping.rule", "Broken."),
        };

        await SendAsync("hi");

        Assert.Equal(outcome, Assert.Single(_durations).Labels["outcome"]);
    }

    [Fact]
    public async Task A_handler_that_throws_is_measured_as_an_exception_and_the_exception_goes_on()
    {
        _answer.Give = _ => throw new InvalidOperationException("A bug.");

        await Assert.ThrowsAsync<InvalidOperationException>(() => SendAsync("hi"));

        Assert.Equal("exception", Assert.Single(_durations).Labels["outcome"]);
    }

    [Fact]
    public async Task A_query_goes_through_the_telemetry_without_a_validation()
    {
        await using var scope = _services.CreateAsyncScope();

        var read = await scope.ServiceProvider.GetRequiredService<IQueryHandler<ReadPing.Query, string>>().HandleAsync(new ReadPing.Query(), Ct);

        Assert.True(read is Error.NotFound);
        Assert.Equal("tests.ping.read", Assert.Single(_spans).DisplayName);
        Assert.Equal("not_found", Assert.Single(_durations).Labels["outcome"]);
    }

    [Fact]
    public void A_request_outside_a_named_use_case_has_no_name()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => UseCaseTelemetry.NameOf(typeof(UseCaseTests)));

        Assert.Contains(typeof(UseCaseTests).FullName!, failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void The_use_cases_of_an_assembly_are_its_IUseCase_classes_in_name_order()
    {
        Assert.Equal([typeof(ReadPing), typeof(SendPing)], UseCaseExtensions.UseCasesOf(typeof(UseCaseTests).Assembly));
    }

    public void Dispose()
    {
        _spanListener.Dispose();
        _meterListener.Dispose();
        _services.Dispose();
    }
}
