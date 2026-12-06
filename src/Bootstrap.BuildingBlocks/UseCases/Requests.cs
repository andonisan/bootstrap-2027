using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.BuildingBlocks.UseCases;

/// <summary>A request that changes state. It may give back the id or the resource it created or changed, and nothing else.</summary>
public interface ICommand<TValue>;

/// <summary>A request that reads state and changes nothing (CQS006 forbids a query handler that writes).</summary>
public interface IQuery<TValue>;

/// <summary>The one handler of a command, injected into its endpoint.</summary>
public interface ICommandHandler<in TCommand, TValue>
    where TCommand : ICommand<TValue>
{
    Task<Result<TValue>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

/// <summary>The one handler of a query, injected into its endpoint.</summary>
public interface IQueryHandler<in TQuery, TValue>
    where TQuery : IQuery<TValue>
{
    Task<Result<TValue>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
