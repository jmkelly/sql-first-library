using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Infrastructure.Persistence;

namespace TheStacks.Ddd.Infrastructure.Repositories;

public sealed class BookRepository(StacksDddDbContext db) : IBookRepository
{
    public Task<Book?> GetAsync(BookId id, CancellationToken cancellationToken = default) =>
        db.Books.FirstOrDefaultAsync(book => book.Id == id, cancellationToken);

    public void Add(Book book) => db.Books.Add(book);
}
