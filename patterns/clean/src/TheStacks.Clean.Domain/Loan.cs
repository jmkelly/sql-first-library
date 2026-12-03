namespace TheStacks.Clean.Domain;

/// <summary>
/// A loan and the fine assessed when it is returned. The entity owns the
/// local invariants: a loan is returned once, and the fine follows from the
/// due date and the daily rate.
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
    }

    public int LoanId { get; private set; }

    public int MemberId { get; private set; }

    public int BookId { get; private set; }

    public DateTime BorrowedAt { get; private set; }

    public DateTime DueAt { get; private set; }

    public DateTime? ReturnedAt { get; private set; }

    public decimal FineAmount { get; private set; }

    public bool FinePaid { get; private set; }

    public bool IsActive => ReturnedAt is null;

    public static Loan Create(int memberId, int bookId, DateTime borrowedAt, LibraryPolicy policy) =>
        new(memberId, bookId, borrowedAt, borrowedAt.AddDays(policy.LoanPeriodDays));

    public static Loan Rehydrate(
        int loanId,
        int memberId,
        int bookId,
        DateTime borrowedAt,
        DateTime dueAt,
        DateTime? returnedAt,
        decimal fineAmount,
        bool finePaid) =>
        new(memberId, bookId, borrowedAt, dueAt)
        {
            LoanId = loanId,
            ReturnedAt = returnedAt,
            FineAmount = fineAmount,
            FinePaid = finePaid
        };

    /// <summary>
    /// Marks the loan returned and assesses the fine. Whole UTC days past the
    /// due date are charged at the policy's daily rate; a zero fine is paid.
    /// </summary>
    public LoanReturn Return(DateTime now, decimal dailyFineRate)
    {
        if (ReturnedAt is not null)
        {
            throw new RuleViolationException("Loan has already been returned.");
        }

        var daysLate = CalculateDaysOverdue(DueAt, null, now);
        var fineAmount = daysLate * dailyFineRate;

        ReturnedAt = now;
        FineAmount = fineAmount;
        FinePaid = fineAmount == 0m;

        return new LoanReturn(LoanId, daysLate, fineAmount, now);
    }

    public void MarkFinePaid() => FinePaid = true;

    /// <summary>
    /// Whole UTC day boundaries crossed after <paramref name="dueAt"/>. An
    /// active loan reports whole days overdue; a returned loan reports zero.
    /// </summary>
    public static int CalculateDaysOverdue(DateTime dueAt, DateTime? returnedAt, DateTime now)
    {
        if (returnedAt is not null || now <= dueAt)
        {
            return 0;
        }

        return Math.Max(0, (now.Date - dueAt.Date).Days);
    }
}

public sealed record LoanReturn(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);
