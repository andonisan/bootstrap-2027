using Bootstrap.BuildingBlocks.Results;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;

namespace Bootstrap.BuildingBlocks.UseCases;

internal static class UseCaseKeys
{
    public const string Handler = "use-case:handler";
    public const string Validated = "use-case:validated";
}

internal interface IDecorator
{
    object Inner { get; }
}

internal sealed class CommandTelemetry<TCommand, TValue>(
    [FromKeyedServices(UseCaseKeys.Validated)] ICommandHandler<TCommand, TValue> inner, UseCaseTelemetry telemetry) : ICommandHandler<TCommand, TValue>, IDecorator
    where TCommand : ICommand<TValue>
{
    public object Inner => inner;

    public Task<Result<TValue>> HandleAsync(TCommand command, CancellationToken cancellationToken) =>
        telemetry.RunAsync(command, () => inner.HandleAsync(command, cancellationToken));
}

internal sealed class QueryTelemetry<TQuery, TValue>(
    [FromKeyedServices(UseCaseKeys.Handler)] IQueryHandler<TQuery, TValue> inner, UseCaseTelemetry telemetry) : IQueryHandler<TQuery, TValue>, IDecorator
    where TQuery : IQuery<TValue>
{
    public object Inner => inner;

    public Task<Result<TValue>> HandleAsync(TQuery query, CancellationToken cancellationToken) =>
        telemetry.RunAsync(query, () => inner.HandleAsync(query, cancellationToken));
}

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
