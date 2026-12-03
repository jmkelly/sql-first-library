namespace TheStacks.ModularMonolith.Web.Contracts;

public sealed record BookResponse(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);

public sealed record MemberResponse(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt,
    int ActiveLoans,
    decimal OutstandingFines);

public sealed record LoanResponse(
    int LoanId,
    int MemberId,
    string MemberName,
    int BookId,
    string BookTitle,
    DateTime BorrowedAt,
    DateTime DueAt,
    DateTime? ReturnedAt,
    decimal FineAmount,
    bool FinePaid,
    int DaysOverdue);

public sealed record BorrowRequest(int MemberId, int BookId);

public sealed record BorrowResponse(
    int LoanId,
    int MemberId,
    int BookId,
    DateTime DueAt);

public sealed record ReturnResponse(
    int LoanId,
    int DaysLate,
    decimal FineAmount,
    DateTime ReturnedAt);

public sealed record PayFinesResponse(int MemberId, decimal AmountPaid);
