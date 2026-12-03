using Microsoft.EntityFrameworkCore;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence;

public sealed class EfBookRepository(LibraryDbContext db) : IBookRepository
{
    public async Task<IReadOnlyList<Book>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Books
            .AsNoTracking()
            .OrderBy(book => book.Title)
            .ToListAsync(cancellationToken);

    public Task<Book?> FindAsync(int bookId, CancellationToken cancellationToken = default) =>
        db.Books.SingleOrDefaultAsync(book => book.BookId == bookId, cancellationToken);
}
