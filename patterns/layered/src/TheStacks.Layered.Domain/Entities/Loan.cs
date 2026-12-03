namespace TheStacks.Layered.Domain.Entities;

public enum LoanState
{
    Active = 0,
    Returned = 1
}

/// <summary>
/// A lending record. This is deliberately an arm's-length data model:
/// the application service, not the entity, owns the lending rules.
/// </summary>
public sealed class Loan
{
    public int LoanId { get; set; }

    public int MemberId { get; set; }

    public int BookId { get; set; }

    public DateTime BorrowedAt { get; set; }

    public DateTime DueAt { get; set; }

    public DateTime? ReturnedAt { get; set; }

    public decimal FineAmount { get; set; }

    public bool FinePaid { get; set; }

    public Member Member { get; set; } = null!;

    public Book Book { get; set; } = null!;

    public LoanState State => ReturnedAt is null ? LoanState.Active : LoanState.Returned;
}
