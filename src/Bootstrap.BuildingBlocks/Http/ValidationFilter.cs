using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace Bootstrap.BuildingBlocks.Http;

public sealed class ValidationFilter<T> : IEndpointFilter
    where T : class
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var argument = context.Arguments.OfType<T>().FirstOrDefault();
        if (argument is null)
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The request body is missing.");

        var results = new List<ValidationResult>();
        if (await Validator.TryValidateObjectAsync(argument, new ValidationContext(argument), results, validateAllProperties: true, context.HttpContext.RequestAborted))
            return await next(context);

        var errors = results
            .SelectMany(result => result.MemberNames.DefaultIfEmpty(string.Empty), (result, member) => (member, message: result.ErrorMessage ?? "Invalid."))
            .GroupBy(error => error.member, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(error => error.message).ToArray(), StringComparer.Ordinal);
        return TypedResults.ValidationProblem(errors);
    }
}
