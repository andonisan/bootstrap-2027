using Bootstrap.BuildingBlocks.Results;
using FluentValidation;
using FluentValidation.Results;

namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>Validators that ask the domain: a field is valid when its value object's factory accepts it, so the rule lives in one place.</summary>
public static class ValidationRules
{
    /// <summary>
    /// The field is valid when <paramref name="create"/>, a value object's factory, gives a value. Otherwise its error is
    /// the failure, with the error's code and message.
    /// </summary>
    public static IRuleBuilderOptionsConditions<T, TField> Creates<T, TField, TValue>(this IRuleBuilder<T, TField> rule, Func<TField, Result<TValue>> create) =>
        rule.Custom((field, context) =>
        {
            if (create(field) is Error error)
                context.AddFailure(new ValidationFailure(context.PropertyPath, error.Message, field) { ErrorCode = error.Code });
        });
}
