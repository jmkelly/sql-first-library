namespace TheStacks.ModularMonolith.Lending;

/// <summary>
/// The lending module's public contract. It owns loan and fine state; callers
/// never see the lending context or its tables.
/// </summary>
public interface ILendingModule
{
    Task<IReadOnlyList<LoanInfo>> GetLoansAsync(
        int? memberId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, MemberLoanSummary>> GetMemberSummariesAsync(
        IReadOnlyCollection<int> memberIds,
        CancellationToken cancellationToken = default);

    Task<BorrowOutcome> BorrowAsync(
        int memberId,
        int bookId,
        CancellationToken cancellationToken = default);

    Task<ReturnOutcome> ReturnAsync(
        int loanId,
        CancellationToken cancellationToken = default);

    Task<PayFinesOutcome> PayFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default);
}

public sealed record LoanInfo(
    int LoanId,
    int MemberId,
    int BookId,
    DateTime BorrowedAt,
    DateTime DueAt,
    DateTime? ReturnedAt,
    decimal FineAmount,
    bool FinePaid,
    int DaysOverdue);

public sealed record MemberLoanSummary(int ActiveLoans, decimal OutstandingFines);

public enum BorrowStatus
{
    Borrowed,
    MemberNotFound,
    MemberInactive,
    BookNotFound,
    BookAlreadyOnLoan,
    LoanLimitReached,
    UnpaidFines
}

public sealed record BorrowOutcome(BorrowStatus Status, int LoanId, DateTime DueAt)
{
    public static BorrowOutcome Failed(BorrowStatus status) => new(status, 0, default);
}

public enum ReturnStatus
{
    Returned,
    LoanNotFound,
    AlreadyReturned
}

public sealed record ReturnOutcome(
    ReturnStatus Status,
    int LoanId,
    int DaysLate,
    decimal FineAmount,
    DateTime ReturnedAt)
{
    public static ReturnOutcome Failed(ReturnStatus status, int loanId) =>
        new(status, loanId, 0, 0m, default);
}

public enum PayFinesStatus
{
    Paid,
    MemberNotFound
}

public sealed record PayFinesOutcome(
    PayFinesStatus Status,
    int MemberId,
    decimal AmountPaid)
{
    public static PayFinesOutcome Failed(PayFinesStatus status, int memberId) =>
        new(status, memberId, 0m);
}
