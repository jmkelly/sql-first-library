namespace TheStacks.Layered.Domain.Entities;

/// <summary>
/// A catalogue entry. The availability flag is a convenience for the UI;
/// the filtered unique index on active loans is the source of truth.
/// </summary>
public sealed class Book
{
    public int BookId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;
}
