namespace TheStacks.Cqrs.Domain;

/// <summary>
/// The book write aggregate. Availability is the book's invariant; a borrowed book
/// cannot be borrowed again.
/// </summary>
public sealed class Book
{
    private Book()
    {
    }

    public Book(string title, string author, string isbn, bool isAvailable)
    {
        Title = title;
        Author = author;
        Isbn = isbn;
        IsAvailable = isAvailable;
    }

    public int BookId { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Author { get; private set; } = string.Empty;

    public string Isbn { get; private set; } = string.Empty;

    public bool IsAvailable { get; private set; }

    /// <summary>Rule: only a book on the shelf can go out.</summary>
    public void MarkBorrowed()
    {
        if (!IsAvailable)
        {
            throw new DomainRuleException("Book is already on loan.");
        }

        IsAvailable = false;
    }

    /// <summary>Returning always puts the book back on the shelf.</summary>
    public void MarkReturned()
    {
        IsAvailable = true;
    }
}
