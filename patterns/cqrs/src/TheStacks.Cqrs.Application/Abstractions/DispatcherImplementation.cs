namespace TheStacks.Cqrs.Application.Abstractions;

/// <summary>
/// Resolves the single handler for a command or query from the DI container.
/// The generic signatures keep both paths type-safe without reflection.
/// </summary>
public sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    public Task<TResult> SendAsync<TCommand, TResult>(
        TCommand command,
        CancellationToken cancellationToken = default)
        where TCommand : ICommand<TResult>
    {
        var handler = (ICommandHandler<TCommand, TResult>?)services.GetService(
            typeof(ICommandHandler<TCommand, TResult>));

        if (handler is null)
        {
            throw new InvalidOperationException(
                $"No command handler is registered for {typeof(TCommand).Name}.");
        }

        return handler.HandleAsync(command, cancellationToken);
    }

    public Task<TResult> AskAsync<TQuery, TResult>(
        TQuery query,
        CancellationToken cancellationToken = default)
        where TQuery : IQuery<TResult>
    {
        var handler = (IQueryHandler<TQuery, TResult>?)services.GetService(
            typeof(IQueryHandler<TQuery, TResult>));

        if (handler is null)
        {
            throw new InvalidOperationException(
                $"No query handler is registered for {typeof(TQuery).Name}.");
        }

        return handler.HandleAsync(query, cancellationToken);
    }
}
