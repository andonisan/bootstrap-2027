using Bootstrap.BuildingBlocks.Results;

namespace Bootstrap.BuildingBlocks.UseCases;

public interface ICommand<TValue>;

public interface IQuery<TValue>;

public interface ICommandHandler<in TCommand, TValue>
    where TCommand : ICommand<TValue>
{
    Task<Result<TValue>> HandleAsync(TCommand command, CancellationToken cancellationToken);
}

public interface IQueryHandler<in TQuery, TValue>
    where TQuery : IQuery<TValue>
{
    Task<Result<TValue>> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
