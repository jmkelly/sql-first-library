namespace TheStacks.Cqrs.Application.Abstractions;

/// <summary>
/// A command handler's transaction boundary. The application layer knows only
/// that a command can begin, commit and save; EF Core supplies the implementation.
/// </summary>
public interface IUnitOfWork
{
    Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IUnitOfWorkTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}
