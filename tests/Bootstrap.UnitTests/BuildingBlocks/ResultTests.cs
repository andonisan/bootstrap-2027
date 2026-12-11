using Bootstrap.BuildingBlocks.Http;
using Bootstrap.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bootstrap.UnitTests.BuildingBlocks;

public sealed class ResultTests
{
    private static readonly Error Missing = new Error.NotFound("thing.not_found", "The thing does not exist.");

    private static Result<int> Value(int value) => value;

    private static Result<int> Failure(Error error) => error;

    [Fact]
    public void Then_runs_on_a_value_and_passes_an_error_through()
    {
        Assert.Equal(3, Value(2).Then(v => (Result<int>)(v + 1)).OrThrow());
        Assert.Same(Missing, Failure(Missing).Then<int, int>(_ => throw new InvalidOperationException("not run")) switch
        {
            int => null,
            Error error => error,
            null => null,
        });
    }

    [Fact]
    public async Task ThenAsync_runs_on_a_value_and_passes_an_error_through()
    {
        Assert.Equal(3, (await Value(2).ThenAsync(v => Task.FromResult<Result<int>>(v + 1))).OrThrow());
        var failed = await Failure(Missing).ThenAsync<int, int>(_ => throw new InvalidOperationException("not run"));
        Assert.True(failed is Error error && error == Missing);
    }

    [Fact]
    public void OrError_turns_a_missing_value_into_the_error()
    {
        Assert.True("found".OrError(Missing) is string found && found == "found");
        Assert.True(((string?)null).OrError(Missing) is Error error && error == Missing);
    }

    [Fact]
    public void OrThrow_gives_the_value_and_throws_on_an_error()
    {
        Assert.Equal(2, Value(2).OrThrow());
        var thrown = Assert.Throws<InvalidOperationException>(() => Failure(Missing).OrThrow());
        Assert.Equal("Expected a value, got thing.not_found: The thing does not exist.", thrown.Message);
    }

    [Fact]
    public async Task A_default_result_is_a_bug_wherever_it_is_read()
    {
        Result<int> unset = default;

        Assert.Contains("default Result<Int32>", Assert.Throws<InvalidOperationException>(() => unset.OrThrow()).Message, StringComparison.Ordinal);
        Assert.Throws<InvalidOperationException>(() => unset.Then(v => (Result<int>)v));
        Assert.Throws<InvalidOperationException>(() => unset.ToHttp(TypedResults.Ok));
        await Assert.ThrowsAsync<InvalidOperationException>(() => unset.ThenAsync(v => Task.FromResult<Result<int>>(v)));
    }

    [Fact]
    public async Task A_value_becomes_the_endpoint_result()
    {
        var ok = Assert.IsType<Ok<int>>(Value(2).ToHttp(TypedResults.Ok).Result);
        Assert.Equal(2, ok.Value);

        var created = Assert.IsType<Created<int>>((await Task.FromResult(Value(3)).ToHttp(v => TypedResults.Created("/things/3", v))).Result);
        Assert.Equal(3, created.Value);
    }

    public static TheoryData<Error, int, string?> Problems => new()
    {
        { new Error.NotFound("list.not_found", "The list does not exist."), StatusCodes.Status404NotFound, null },
        { new Error.Conflict("list.changed", "Changed."), StatusCodes.Status409Conflict, "urn:bootstrap:conflict:list.changed" },
        { new Error.Rule(new RuleCode("list.full"), "Full."), StatusCodes.Status422UnprocessableEntity, "urn:bootstrap:rule:list.full" },
    };

    [Theory]
    [MemberData(nameof(Problems))]
    public void Each_kind_of_error_has_its_status_and_type(Error error, int status, string? type)
    {
        var problem = Assert.IsType<ProblemHttpResult>(Failure(error).ToHttp(TypedResults.Ok).Result);

        Assert.Equal(status, problem.StatusCode);
        Assert.Equal(error.Message, problem.ProblemDetails.Title);
        if (type is not null)
            Assert.Equal(type, problem.ProblemDetails.Type);
    }

    [Fact]
    public void A_validation_error_is_a_validation_problem_on_its_field()
    {
        var problem = new Error.Validation("item.title", "The title is required.", "Title").ToProblem();

        Assert.Equal(StatusCodes.Status400BadRequest, problem.StatusCode);
        var details = Assert.IsType<HttpValidationProblemDetails>(problem.ProblemDetails);
        Assert.Equal(["The title is required."], details.Errors["Title"]);
    }

    [Fact]
    public void A_conflict_that_knows_the_current_value_sends_it_and_one_that_does_not_sends_nothing()
    {
        var current = new { State = "On" };

        var known = new Error.Conflict("flag.changed", "Changed.") { Current = current }.ToProblem();
        var unknown = new Error.Conflict("flag.changed", "Changed.").ToProblem();

        Assert.Same(current, known.ProblemDetails.Extensions[ResultHttp.CurrentExtension]);
        Assert.False(unknown.ProblemDetails.Extensions.ContainsKey(ResultHttp.CurrentExtension));
    }
}
