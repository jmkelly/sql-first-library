using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Application.Abstractions.Persistence;

public interface IBookRepository
{
    Task<IReadOnlyList<Book>> ListAsync(CancellationToken cancellationToken = default);

    Task<Book?> FindAsync(int bookId, CancellationToken cancellationToken = default);
}
