namespace TheStacks.EfCore.Web.Models;

public sealed class Loan
{
    public int LoanId { get; set; }

    public int MemberId { get; set; }

    public Member Member { get; set; } = null!;

    public int BookId { get; set; }

    public Book Book { get; set; } = null!;

    public DateTime BorrowedAt { get; set; }

    public DateTime DueAt { get; set; }

    public DateTime? ReturnedAt { get; set; }

    public decimal FineAmount { get; set; }

    public bool FinePaid { get; set; }
}
