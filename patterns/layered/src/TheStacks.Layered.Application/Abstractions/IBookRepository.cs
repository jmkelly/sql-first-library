using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Application.Abstractions;

/// <summary>
/// Repository port for the catalogue. The application layer knows only this
/// interface; EF Core lives behind it in the infrastructure layer.
/// </summary>
public interface IBookRepository
{
    Task<IReadOnlyList<Book>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads a book inside the caller's immediate write transaction, which
    /// serializes concurrent borrows before they inspect availability.
    /// </summary>
    Task<Book?> GetForUpdateAsync(int bookId, CancellationToken cancellationToken = default);
}
