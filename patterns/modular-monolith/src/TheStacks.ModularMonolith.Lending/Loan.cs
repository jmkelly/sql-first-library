namespace TheStacks.ModularMonolith.Lending;

/// <summary>The loan aggregate owns its own state transitions.</summary>
internal sealed class Loan
{
    public int LoanId { get; set; }

    public int MemberId { get; set; }

    public int BookId { get; set; }

    public DateTime BorrowedAt { get; set; }

    public DateTime DueAt { get; set; }

    public DateTime? ReturnedAt { get; set; }

    public decimal FineAmount { get; set; }

    public bool FinePaid { get; set; }

    public static Loan Create(int memberId, int bookId, DateTime borrowedAt, DateTime dueAt) =>
        new()
        {
            MemberId = memberId,
            BookId = bookId,
            BorrowedAt = borrowedAt,
            DueAt = dueAt,
            FineAmount = 0m,
            FinePaid = false
        };

    /// <summary>
    /// Marks the loan returned and assesses the whole-day fine. SQL-first uses
    /// DATEDIFF(day, DueAt, now), so compare UTC dates rather than elapsed
    /// 24-hour spans.
    /// </summary>
    public int Return(DateTime returnedAt, decimal dailyFineRate)
    {
        if (ReturnedAt is not null)
        {
            throw new InvalidOperationException("Loan has already been returned.");
        }

        var daysLate = returnedAt.Date > DueAt.Date
            ? (returnedAt.Date - DueAt.Date).Days
            : 0;

        ReturnedAt = returnedAt;
        FineAmount = daysLate * dailyFineRate;
        FinePaid = FineAmount == 0m;

        return daysLate;
    }

    public void MarkFinePaid()
    {
        if (ReturnedAt is null)
        {
            throw new InvalidOperationException("An active loan has no assessed fine.");
        }

        FinePaid = true;
    }
}
