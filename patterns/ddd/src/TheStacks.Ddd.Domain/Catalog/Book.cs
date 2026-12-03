using TheStacks.Ddd.Domain.Common;

namespace TheStacks.Ddd.Domain.Catalog;

public sealed class Book : AggregateRoot
{
    private Book()
    {
    }

    private Book(BookId id, string title, string author, string isbn, bool isAvailable)
    {
        Id = id;
        Title = title;
        Author = author;
        Isbn = isbn;
        IsAvailable = isAvailable;
    }

    public BookId Id { get; private set; }

    public string Title { get; private set; } = string.Empty;

    public string Author { get; private set; } = string.Empty;

    public string Isbn { get; private set; } = string.Empty;

    public bool IsAvailable { get; private set; }

    public static Book Register(string title, string author, string isbn)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new ArgumentException("A book title is required.", nameof(title));
        }

        return new Book(BookId.None, title.Trim(), author.Trim(), isbn.Trim(), true);
    }

    /// <summary>The book guards its own availability.</summary>
    public void MarkBorrowed()
    {
        if (!IsAvailable)
        {
            throw new BookAlreadyOnLoanException();
        }

        IsAvailable = false;
    }

    public void MarkReturned() => IsAvailable = true;
}
