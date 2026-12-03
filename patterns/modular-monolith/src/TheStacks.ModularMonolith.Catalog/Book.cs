namespace TheStacks.ModularMonolith.Catalog;

/// <summary>Internal to the catalogue module; never exposed across a boundary.</summary>
internal sealed class Book
{
    public int BookId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;
}
