using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Domain.Entities;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Infrastructure.Repositories;

public sealed class EfBookRepository : IBookRepository
{
    private readonly LibraryDbContext _db;

    public EfBookRepository(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Book>> GetAllAsync(
        CancellationToken cancellationToken = default) =>
        await _db.Books
            .AsNoTracking()
            .OrderBy(book => book.Title)
            .ToListAsync(cancellationToken);

    public Task<Book?> GetForUpdateAsync(
        int bookId,
        CancellationToken cancellationToken = default) =>
        _db.Books.SingleOrDefaultAsync(book => book.BookId == bookId, cancellationToken);
}
