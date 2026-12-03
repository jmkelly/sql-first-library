using TheStacks.Ddd.Domain.Common;
using TheStacks.Ddd.Domain.Events;

namespace TheStacks.Ddd.Domain.Lending;

public sealed class Loan : AggregateRoot
{
    private Loan()
    {
    }

    private Loan(
        LoanId id,
        Members.MemberId memberId,
        Catalog.BookId bookId,
        DateTime borrowedAt,
        DueDate dueAt,
        Money fine,
        bool finePaid,
        DateTime? returnedAt)
    {
        Id = id;
        MemberId = memberId;
        BookId = bookId;
        BorrowedAt = borrowedAt;
        DueAt = dueAt;
        Fine = fine;
        FinePaid = finePaid;
        ReturnedAt = returnedAt;
    }

    public LoanId Id { get; private set; }

    public Members.MemberId MemberId { get; private set; }

    public Catalog.BookId BookId { get; private set; }

    public DateTime BorrowedAt { get; private set; }

    public DueDate DueAt { get; private set; }

    public DateTime? ReturnedAt { get; private set; }

    public Money Fine { get; private set; }

    public bool FinePaid { get; private set; }

    public bool IsActive => ReturnedAt is null;

    /// <summary>Creates a loan with the policy's due date and records the moment.</summary>
    public static Loan Borrow(
        Members.MemberId memberId,
        Catalog.BookId bookId,
        DateTime now,
        LibraryPolicy? policy = null)
    {
        policy ??= LibraryPolicy.Default;

        var borrowedAt = Utc.Normalize(now);
        var dueAt = DueDate.From(borrowedAt.AddDays(policy.LoanPeriodDays));
        var loan = new Loan(LoanId.None, memberId, bookId, borrowedAt, dueAt, Money.Zero, false, null);
        loan.Record(new BookBorrowed(memberId, bookId, borrowedAt, dueAt));
        return loan;
    }

    /// <summary>
    /// The loan owns lateness and fine assessment. Returning an already-returned
    /// loan is a rule violation, not an idempotent no-op.
    /// </summary>
    public LoanReturn Return(DateTime now, LibraryPolicy? policy = null)
    {
        if (ReturnedAt is not null)
        {
            throw new LoanAlreadyReturnedException();
        }

        policy ??= LibraryPolicy.Default;

        var returnedAt = Utc.Normalize(now);
        var daysLate = DueAt.DaysLateAt(returnedAt);
        var fine = Money.FromDaysLate(daysLate, policy.DailyFineRate);

        ReturnedAt = returnedAt;
        Fine = fine;
        FinePaid = fine.IsZero;

        Record(new BookReturned(Id, MemberId, BookId, daysLate, fine, returnedAt));

        return new LoanReturn(daysLate, fine, returnedAt);
    }

    /// <summary>Marks an assessed fine paid and returns the amount cleared.</summary>
    public Money PayFine()
    {
        if (ReturnedAt is null || FinePaid)
        {
            return Money.Zero;
        }

        FinePaid = true;
        return Fine;
    }
}
