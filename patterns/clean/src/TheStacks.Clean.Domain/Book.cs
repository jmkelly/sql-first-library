namespace TheStacks.Clean.Domain;

/// <summary>
/// A book on the shelf. The entity owns the local invariant that a book which
/// is already on loan cannot be borrowed again.
/// </summary>
public sealed class Book
{
    private Book()
    {
    }

    public Book(string title, string author, string isbn)
    {
        Title = title;
        Author = author;
        Isbn = isbn;
        IsAvailable = true;
    }

    public int BookId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Author { get; private set; } = string.Empty;

    public string Isbn { get; private set; } = string.Empty;

    public bool IsAvailable { get; private set; }

    /// <summary>
    /// Reconstitutes a book from persistence or a test fixture.
    /// </summary>
    public static Book Rehydrate(int bookId, string title, string author, string isbn, bool isAvailable) =>
        new(title, author, isbn)
        {
            BookId = bookId,
            IsAvailable = isAvailable
        };

    public void EnsureAvailable()
    {
        if (!IsAvailable)
        {
            throw new RuleViolationException("Book is already on loan.");
        }
    }

    public void MarkBorrowed()
    {
        EnsureAvailable();
        IsAvailable = false;
    }

    public void MarkReturned() => IsAvailable = true;
}
