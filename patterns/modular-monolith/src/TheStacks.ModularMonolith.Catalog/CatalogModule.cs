using Microsoft.EntityFrameworkCore;

namespace TheStacks.ModularMonolith.Catalog;

internal sealed class CatalogModule : ICatalogModule
{
    private readonly CatalogDbContext _db;

    public CatalogModule(CatalogDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<BookInfo>> GetBooksAsync(
        CancellationToken cancellationToken = default)
    {
        var books = await _db.Books
            .AsNoTracking()
            .OrderBy(x => x.Title)
            .ToListAsync(cancellationToken);

        return books.Select(ToInfo).ToArray();
    }

    public async Task<IReadOnlyDictionary<int, BookInfo>> GetBooksByIdsAsync(
        IReadOnlyCollection<int> bookIds,
        CancellationToken cancellationToken = default)
    {
        if (bookIds.Count == 0)
        {
            return new Dictionary<int, BookInfo>();
        }

        var books = await _db.Books
            .AsNoTracking()
            .Where(x => bookIds.Contains(x.BookId))
            .ToListAsync(cancellationToken);

        return books.ToDictionary(x => x.BookId, ToInfo);
    }

    public async Task<BookInfo?> GetBookAsync(
        int bookId,
        CancellationToken cancellationToken = default)
    {
        var book = await _db.Books
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.BookId == bookId, cancellationToken);

        return book is null ? null : ToInfo(book);
    }

    public async Task<BookReservation> ReserveBookAsync(
        int bookId,
        CancellationToken cancellationToken = default)
    {
        // A single conditional UPDATE is the reservation. There is no
        // read-then-write window for a second borrower to slip through.
        var updated = await _db.Books
            .Where(x => x.BookId == bookId && x.IsAvailable)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.IsAvailable, false),
                cancellationToken);

        if (updated == 1)
        {
            return new BookReservation(BookReservationStatus.Reserved);
        }

        var exists = await _db.Books
            .AsNoTracking()
            .AnyAsync(x => x.BookId == bookId, cancellationToken);

        return new BookReservation(
            exists ? BookReservationStatus.Unavailable : BookReservationStatus.NotFound);
    }

    public Task ReleaseBookAsync(int bookId, CancellationToken cancellationToken = default) =>
        _db.Books
            .Where(x => x.BookId == bookId && !x.IsAvailable)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(x => x.IsAvailable, true),
                cancellationToken);

    private static BookInfo ToInfo(Book book) =>
        new(book.BookId, book.Title, book.Author, book.Isbn, book.IsAvailable);
}
