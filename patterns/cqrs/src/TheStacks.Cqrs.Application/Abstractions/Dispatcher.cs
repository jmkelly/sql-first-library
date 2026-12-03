namespace TheStacks.Cqrs.Application.Abstractions;

/// <summary>A write request. Commands are handled by exactly one handler.</summary>
public interface ICommand<TResult>
{
}

/// <summary>A read request. Queries never touch the write model.</summary>
public interface IQuery<TResult>
{
}

public interface ICommandHandler<in TCommand, TResult>
    where TCommand : ICommand<TResult>
{
    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken = default);
}

public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken = default);
}

/// <summary>
/// The hand-rolled dispatcher. It is intentionally tiny: resolve one handler from
/// the container and invoke it. There is no MediatR and no message broker.
/// </summary>
public interface IDispatcher
{
    Task<TResult> SendAsync<TCommand, TResult>(
        TCommand command,
        CancellationToken cancellationToken = default)
        where TCommand : ICommand<TResult>;

    Task<TResult> AskAsync<TQuery, TResult>(
        TQuery query,
        CancellationToken cancellationToken = default)
        where TQuery : IQuery<TResult>;
}
