namespace TheStacks.ModularMonolith.Catalog;

/// <summary>
/// The catalogue module's public contract. This is the only surface other
/// modules, or the web composition root, may use to reach catalogue data.
/// </summary>
public interface ICatalogModule
{
    Task<IReadOnlyList<BookInfo>> GetBooksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, BookInfo>> GetBooksByIdsAsync(
        IReadOnlyCollection<int> bookIds,
        CancellationToken cancellationToken = default);

    Task<BookInfo?> GetBookAsync(int bookId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically takes the book off the shelf. The update is conditional on
    /// <c>IsAvailable = 1</c>, so two callers cannot both reserve the same book.
    /// </summary>
    Task<BookReservation> ReserveBookAsync(int bookId, CancellationToken cancellationToken = default);

    /// <summary>Puts the book back on the shelf after a return or a failed borrow.</summary>
    Task ReleaseBookAsync(int bookId, CancellationToken cancellationToken = default);
}

public sealed record BookInfo(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);

public enum BookReservationStatus
{
    Reserved,
    NotFound,
    Unavailable
}

public sealed record BookReservation(BookReservationStatus Status);
