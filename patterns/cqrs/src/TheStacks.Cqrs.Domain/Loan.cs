namespace TheStacks.Cqrs.Domain;

/// <summary>
/// The loan write aggregate. It owns the 14-day due date and the late-fine rule:
/// whole UTC days past <see cref="DueAt"/> times the policy's daily rate.
/// </summary>
public sealed class Loan
{
    private Loan()
    {
    }

    private Loan(int memberId, int bookId, DateTime borrowedAt, DateTime dueAt)
    {
        MemberId = memberId;
        BookId = bookId;
        BorrowedAt = borrowedAt;
        DueAt = dueAt;
        FineAmount = 0m;
        FinePaid = false;
    }

    public int LoanId { get; private set; }

    public int MemberId { get; private set; }

    public int BookId { get; private set; }

    public DateTime BorrowedAt { get; private set; }

    public DateTime DueAt { get; private set; }

    public DateTime? ReturnedAt { get; private set; }

    public decimal FineAmount { get; private set; }

    public bool FinePaid { get; private set; }

    public static Loan Borrow(int memberId, int bookId, DateTime now, int loanPeriodDays)
    {
        if (loanPeriodDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(loanPeriodDays));
        }

        return new Loan(memberId, bookId, now, now.AddDays(loanPeriodDays));
    }

    /// <summary>
    /// Rule 4 and 5: stamp the return, assess whole days late, and mark a zero fine
    /// as already paid. A positive fine stays unpaid until the member settles it.
    /// </summary>
    public LoanReturn Return(DateTime now, decimal dailyFineRate)
    {
        if (ReturnedAt is not null)
        {
            throw new DomainRuleException("Loan has already been returned.");
        }

        var daysLate = now > DueAt
            ? (int)Math.Floor((now - DueAt).TotalDays)
            : 0;

        var fineAmount = daysLate * dailyFineRate;

        ReturnedAt = now;
        FineAmount = fineAmount;
        FinePaid = fineAmount == 0m;

        return new LoanReturn(LoanId, daysLate, fineAmount, now);
    }

    /// <summary>
    /// Marks a returned, unpaid fine as paid. Returns the amount settled, or zero
    /// when there is nothing left to pay.
    /// </summary>
    public decimal SettleFine()
    {
        if (ReturnedAt is null || FinePaid)
        {
            return 0m;
        }

        FinePaid = true;
        return FineAmount;
    }
}

public sealed record LoanReturn(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);
