namespace TheStacks.Layered.Application.Abstractions;

/// <summary>
/// A unit of work owned by the infrastructure layer. The application service
/// starts an immediate write transaction, calls repositories, then commits or
/// rolls back.
/// </summary>
public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(
        CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}
