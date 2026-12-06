using Bootstrap.BuildingBlocks.Results;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Bootstrap.BuildingBlocks.Http;

public static class ResultHttp
{
    public const string RuleType = "urn:bootstrap:rule:";
    public const string ConflictType = "urn:bootstrap:conflict:";

    public const string CurrentExtension = "current";

    public static Results<TOk, ProblemHttpResult> ToHttp<T, TOk>(this Result<T> result, Func<T, TOk> ok)
        where TOk : IResult => result switch
        {
            T value => ok(value),
            Error error => error.ToProblem(),
            null => throw ResultExtensions.Unset<T>(),
        };

    public static async Task<Results<TOk, ProblemHttpResult>> ToHttp<T, TOk>(this Task<Result<T>> result, Func<T, TOk> ok)
        where TOk : IResult =>
        (await result).ToHttp(ok);

    public static ProblemHttpResult ToProblem(this Error error) => error switch
    {
        Error.NotFound notFound => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound, title: notFound.Message),
        Error.Conflict conflict => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: conflict.Message, type: ConflictType + conflict.Code,
            extensions: conflict.Current is null ? null : new Dictionary<string, object?>(StringComparer.Ordinal) { [CurrentExtension] = conflict.Current }),
        Error.Validation invalid => TypedResults.Problem(new HttpValidationProblemDetails(new Dictionary<string, string[]>(StringComparer.Ordinal) { [invalid.Field] = [invalid.Message] })
        {
            Status = StatusCodes.Status400BadRequest,
        }),
        Error.Rule rule => TypedResults.Problem(statusCode: StatusCodes.Status422UnprocessableEntity, title: rule.Message, type: RuleType + rule.Code),
    };
}
