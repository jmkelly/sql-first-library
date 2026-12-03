namespace TheStacks.Layered.Application.Exceptions;

/// <summary>
/// The exact messages in docs/CONTRACT.md. Keep them here so the service and
/// its tests cannot drift from the shared contract.
/// </summary>
public static class LibraryMessages
{
    public const string MemberInactive = "Member is inactive.";
    public const string BookAlreadyOnLoan = "Book is already on loan.";
    public const string LoanLimitReached = "Member has reached the active loan limit.";
    public const string MemberHasUnpaidFines = "Member has unpaid fines.";
    public const string LoanAlreadyReturned = "Loan has already been returned.";

    public const string MemberNotFound = "Member not found.";
    public const string BookNotFound = "Book not found.";
    public const string LoanNotFound = "Loan not found.";
}
