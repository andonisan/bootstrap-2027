using Bootstrap.BuildingBlocks.Results;
using FluentValidation;
using FluentValidation.Results;

namespace Bootstrap.BuildingBlocks.UseCases;

public static class ValidationRules
{
    public static IRuleBuilderOptionsConditions<T, TField> Creates<T, TField, TValue>(this IRuleBuilder<T, TField> rule, Func<TField, Result<TValue>> create) =>
        rule.Custom((field, context) =>
        {
            if (create(field) is Error error)
                context.AddFailure(new ValidationFailure(context.PropertyPath, error.Message, field) { ErrorCode = error.Code });
        });
}
