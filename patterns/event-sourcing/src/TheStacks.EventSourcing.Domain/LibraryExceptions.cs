namespace TheStacks.EventSourcing.Domain;

public enum LibraryErrorKind
{
    RuleViolation,
    NotFound
}

/// <summary>
/// A domain failure with the exact message the shared contract expects.
/// The web adapter maps <see cref="Kind"/> to 400 or 404.
/// </summary>
public abstract class LibraryException : Exception
{
    protected LibraryException(string message, LibraryErrorKind kind)
        : base(message)
    {
        Kind = kind;
    }

    public LibraryErrorKind Kind { get; }
}

public sealed class MemberNotFoundException()
    : LibraryException("Member not found.", LibraryErrorKind.NotFound);

public sealed class BookNotFoundException()
    : LibraryException("Book not found.", LibraryErrorKind.NotFound);

public sealed class LoanNotFoundException()
    : LibraryException("Loan not found.", LibraryErrorKind.NotFound);

public sealed class MemberInactiveException()
    : LibraryException("Member is inactive.", LibraryErrorKind.RuleViolation);

public sealed class BookAlreadyOnLoanException()
    : LibraryException("Book is already on loan.", LibraryErrorKind.RuleViolation);

public sealed class LoanLimitReachedException()
    : LibraryException("Member has reached the active loan limit.", LibraryErrorKind.RuleViolation);

public sealed class UnpaidFinesException()
    : LibraryException("Member has unpaid fines.", LibraryErrorKind.RuleViolation);

public sealed class LoanAlreadyReturnedException()
    : LibraryException("Loan has already been returned.", LibraryErrorKind.RuleViolation);

public sealed class InvalidLoanOperationException(string message)
    : LibraryException(message, LibraryErrorKind.RuleViolation);

/// <summary>
/// Raised when an expected-version append loses a race. The caller rehydrates
/// the aggregate and re-evaluates the command.
/// </summary>
public sealed class ConcurrencyException()
    : Exception("The event stream was modified concurrently.");
