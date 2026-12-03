namespace TheStacks.EfCore.Web.Models;

/// <summary>A deliberately anemic row: public setters, no behaviour.</summary>
public sealed class Book
{
    public int BookId { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Author { get; set; } = string.Empty;

    public string Isbn { get; set; } = string.Empty;

    public bool IsAvailable { get; set; } = true;

    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}
