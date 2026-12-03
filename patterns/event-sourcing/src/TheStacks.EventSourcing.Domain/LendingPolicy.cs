namespace TheStacks.EventSourcing.Domain;

public sealed record MemberSnapshot(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt);

public sealed record BookSnapshot(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);

/// <summary>
/// Cross-aggregate eligibility. A Loan only knows itself; whether a member may
/// borrow at all is a policy over the member, the book and the current counts.
/// </summary>
public static class LendingPolicy
{
    public static void EnsureCanBorrow(
        MemberSnapshot member,
        BookSnapshot book,
        int activeLoans,
        Money outstandingFines,
        LibrarySettings settings)
    {
        if (!member.IsActive)
        {
            throw new MemberInactiveException();
        }

        if (!book.IsAvailable)
        {
            throw new BookAlreadyOnLoanException();
        }

        if (activeLoans >= settings.MaxActiveLoans)
        {
            throw new LoanLimitReachedException();
        }

        if (outstandingFines.Amount > 0m)
        {
            throw new UnpaidFinesException();
        }
    }
}
