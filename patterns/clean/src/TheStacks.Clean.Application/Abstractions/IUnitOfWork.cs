namespace TheStacks.Clean.Application.Abstractions;

/// <summary>
/// Application-level unit of work. Write use cases open a transaction here,
/// mutate through the repositories, save, and commit. The adapter chooses the
/// database-specific mechanism.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts a write transaction. The adapter is expected to acquire the write
    /// lock up front so concurrent borrows cannot both read a book as available.
    /// </summary>
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);

    Task RollbackAsync(CancellationToken cancellationToken = default);
}
