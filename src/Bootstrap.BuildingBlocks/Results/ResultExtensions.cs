namespace Bootstrap.BuildingBlocks.Results;

public static class ResultExtensions
{
    public static Result<T> OrError<T>(this T? value, Error missing)
        where T : class =>
        value is null ? missing : value;

    public static Result<TOut> Then<T, TOut>(this Result<T> result, Func<T, Result<TOut>> next) => result switch
    {
        T value => next(value),
        Error error => error,
        null => throw Unset<T>(),
    };

    public static async Task<Result<TOut>> ThenAsync<T, TOut>(this Result<T> result, Func<T, Task<Result<TOut>>> next) => result switch
    {
        T value => await next(value),
        Error error => error,
        null => throw Unset<T>(),
    };

    public static T OrThrow<T>(this Result<T> result) => result switch
    {
        T value => value,
        Error error => throw new InvalidOperationException($"Expected a value, got {error.Code}: {error.Message}"),
        null => throw Unset<T>(),
    };

    internal static InvalidOperationException Unset<T>() =>
        new($"A default Result<{typeof(T).Name}> holds neither a value nor an error: the code that made it is wrong.");
}
