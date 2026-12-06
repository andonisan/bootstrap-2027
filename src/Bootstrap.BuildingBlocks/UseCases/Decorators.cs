using Bootstrap.BuildingBlocks.Results;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>
/// The keys of the handlers a decorator wraps. The endpoint injects the unkeyed contract, the telemetry decorator; it wraps
/// the validation decorator (commands only), which wraps the module's handler. Every link is a registered type, so the
/// container validates the whole chain when it is built.
/// </summary>
internal static class UseCaseKeys
{
    public const string Handler = "use-case:handler";
    public const string Validated = "use-case:validated";
}

/// <summary>A decorator, and the handler it wraps.</summary>
internal interface IDecorator
{
    object Inner { get; }
}

/// <summary>Opens the span of a command and measures it.</summary>
internal sealed class CommandTelemetry<TCommand, TValue>(
    [FromKeyedServices(UseCaseKeys.Validated)] ICommandHandler<TCommand, TValue> inner, UseCaseTelemetry telemetry) : ICommandHandler<TCommand, TValue>, IDecorator
    where TCommand : ICommand<TValue>
{
    public object Inner => inner;

    public Task<Result<TValue>> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        telemetry.RunAsync(command, () => inner.HandleAsync(command, cancellationToken));
}

/// <summary>Opens the span of a query and measures it. A query has no validator: what it reads comes from the route.</summary>
internal sealed class QueryTelemetry<TQuery, TValue>(
    [FromKeyedServices(UseCaseKeys.Handler)] IQueryHandler<TQuery, TValue> inner, UseCaseTelemetry telemetry) : IQueryHandler<TQuery, TValue>, IDecorator
    where TQuery : IQuery<TValue>
{
    public object Inner => inner;

    public Task<Result<TValue>> HandleAsync(TQuery query, CancellationToken cancellationToken) =>
        telemetry.RunAsync(query, () => inner.HandleAsync(query, cancellationToken));
}

/// <summary>
/// Runs the command's validators before its handler. The first failure is the answer, as <see cref="Error.Validation"/>
/// on its field, and the handler does not run; nothing throws.
/// </summary>
internal sealed class CommandValidation<TCommand, TValue>(
    [FromKeyedServices(UseCaseKeys.Handler)] ICommandHandler<TCommand, TValue> inner, IEnumerable<IValidator<TCommand>> validators) : ICommandHandler<TCommand, TValue>, IDecorator
    where TCommand : ICommand<TValue>
{
    public object Inner => inner;

    public async Task<Result<TValue>> HandleAsync(TCommand command, CancellationToken cancellationToken)
    {
        foreach (var validator in validators)
        {
            var validation = await validator.ValidateAsync(command, cancellationToken);
            if (validation.Errors is [var failure, ..])
                return new Error.Validation(failure.ErrorCode, failure.ErrorMessage, failure.PropertyName);
        }
        return await inner.HandleAsync(command, cancellationToken);
    }
}
