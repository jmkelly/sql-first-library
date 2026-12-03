namespace TheStacks.EventSourcing.Infrastructure.Projections;

public sealed record BookView(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);

public sealed record MemberView(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt,
    int ActiveLoans,
    decimal OutstandingFines);

public sealed record LoanView(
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
