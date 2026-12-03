using TheStacks.EventSourcing.Domain.Events;

namespace TheStacks.EventSourcing.Domain;

/// <summary>
/// The lending aggregate. It has no persistence code: it is built by
/// replaying its events and each command returns the event that must be
/// appended. Rehydrating an existing stream is the only way to reconstruct it.
/// </summary>
public sealed class Loan
{
    private readonly List<LibraryEvent> _uncommittedEvents = [];

    private Loan()
    {
    }

    public LoanId Id { get; private set; }

    public MemberId MemberId { get; private set; }

    public BookId BookId { get; private set; }

    public DateTime BorrowedAt { get; private set; }

    public DateTime DueAt { get; private set; }

    public DateTime? ReturnedAt { get; private set; }

    public int DaysLate { get; private set; }

    public Money FineAmount { get; private set; } = Money.Zero;

    public bool FinePaid { get; private set; }

    public int Version { get; private set; }

    public bool IsReturned => ReturnedAt is not null;

    public IReadOnlyList<LibraryEvent> UncommittedEvents => _uncommittedEvents;

    public static Loan Borrow(
        LoanId id,
        MemberId memberId,
        BookId bookId,
        DateTime borrowedAtUtc,
        int loanPeriodDays)
    {
        if (loanPeriodDays <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(loanPeriodDays), "The loan period must be positive.");
        }

        EnsureUtc(borrowedAtUtc);

        var loan = new Loan { Id = id };
        loan.Apply(
            new LoanBorrowed(
                memberId.Value,
                bookId.Value,
                borrowedAtUtc,
                borrowedAtUtc.AddDays(loanPeriodDays)),
            track: true);

        return loan;
    }

    public static Loan Rehydrate(LoanId id, IEnumerable<LibraryEvent> events)
    {
        var loan = new Loan { Id = id };

        foreach (var libraryEvent in events)
        {
            if (libraryEvent is not (LoanBorrowed or LoanReturned or LoanFinePaid))
            {
                throw new InvalidOperationException(
                    $"Event '{libraryEvent.GetType().Name}' does not belong to loan stream '{id}'.");
            }

            loan.Apply(libraryEvent, track: false);
        }

        if (loan.Version == 0)
        {
            throw new InvalidOperationException($"Loan stream '{id}' is empty.");
        }

        return loan;
    }

    public LoanReturned Return(DateTime returnedAtUtc, decimal dailyFineRate)
    {
        if (IsReturned)
        {
            throw new LoanAlreadyReturnedException();
        }

        EnsureUtc(returnedAtUtc);

        // Whole UTC calendar days, matching SQLite date() day boundaries.
        var daysLate = returnedAtUtc > DueAt
            ? (returnedAtUtc.Date - DueAt.Date).Days
            : 0;

        var fine = Money.AssessFine(daysLate, dailyFineRate);
        var returned = new LoanReturned(returnedAtUtc, daysLate, fine.Amount);

        Apply(returned, track: true);
        return returned;
    }

    public LoanFinePaid PayFine(DateTime paidAtUtc)
    {
        if (!IsReturned)
        {
            throw new InvalidLoanOperationException("Loan has not been returned.");
        }

        if (FinePaid)
        {
            throw new InvalidLoanOperationException("Loan fine has already been paid.");
        }

        if (FineAmount.Amount == 0m)
        {
            throw new InvalidLoanOperationException("Loan has no fine to pay.");
        }

        EnsureUtc(paidAtUtc);

        var paid = new LoanFinePaid(paidAtUtc);
        Apply(paid, track: true);
        return paid;
    }

    private void Apply(LibraryEvent libraryEvent, bool track)
    {
        switch (libraryEvent)
        {
            case LoanBorrowed borrowed:
                if (Version != 0)
                {
                    throw new InvalidOperationException("LoanBorrowed must be the first event in a loan stream.");
                }

                MemberId = new MemberId(borrowed.MemberId);
                BookId = new BookId(borrowed.BookId);
                BorrowedAt = borrowed.BorrowedAt;
                DueAt = borrowed.DueAt;

                if (DueAt <= BorrowedAt)
                {
                    throw new InvalidOperationException("The due date must be after the borrowed date.");
                }

                break;

            case LoanReturned returned:
                if (Version == 0)
                {
                    throw new InvalidOperationException("LoanReturned requires a preceding LoanBorrowed event.");
                }

                if (IsReturned)
                {
                    throw new InvalidOperationException("LoanReturned cannot be applied twice.");
                }

                ReturnedAt = returned.ReturnedAt;
                DaysLate = returned.DaysLate;
                FineAmount = new Money(returned.FineAmount);
                FinePaid = returned.FineAmount == 0m;
                break;

            case LoanFinePaid:
                if (!IsReturned)
                {
                    throw new InvalidOperationException("LoanFinePaid requires a returned loan.");
                }

                if (FinePaid)
                {
                    throw new InvalidOperationException("LoanFinePaid cannot be applied twice.");
                }

                FinePaid = true;
                break;

            default:
                throw new InvalidOperationException(
                    $"Event '{libraryEvent.GetType().Name}' cannot be applied to a loan.");
        }

        Version++;

        if (track)
        {
            _uncommittedEvents.Add(libraryEvent);
        }
    }

    private static void EnsureUtc(DateTime value)
    {
        if (value.Kind != DateTimeKind.Utc)
        {
            throw new ArgumentException("Domain timestamps must be UTC.", nameof(value));
        }
    }
}
