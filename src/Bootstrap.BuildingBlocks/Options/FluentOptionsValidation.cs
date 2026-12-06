using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bootstrap.BuildingBlocks.Options;

public static class FluentOptionsValidation
{
    public static OptionsBuilder<TOptions> ValidateWith<TOptions>(this OptionsBuilder<TOptions> builder, IValidator<TOptions> validator)
        where TOptions : class
    {
        builder.Services.AddSingleton<IValidateOptions<TOptions>>(new Validation<TOptions>(builder.Name, validator));
        return builder;
    }

    private sealed class Validation<TOptions>(string builderName, IValidator<TOptions> validator) : IValidateOptions<TOptions>
        where TOptions : class
    {
        public ValidateOptionsResult Validate(string? name, TOptions options)
        {
            if (!string.Equals(builderName, name, StringComparison.Ordinal))
                return ValidateOptionsResult.Skip;
            var result = validator.Validate(options);
            return result.IsValid
                ? ValidateOptionsResult.Success
                : ValidateOptionsResult.Fail(result.Errors.Select(failure => $"{typeof(TOptions).Name}.{failure.PropertyName}: {failure.ErrorMessage}"));
        }
    }
}
