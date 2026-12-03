namespace TheStacks.Layered.Application.Models;

// Success DTOs are intentionally PascalCase. The web layer configures
// System.Text.Json with PropertyNamingPolicy = null so the shared UI receives
// the names in docs/CONTRACT.md exactly.

public sealed record BookDto(
    int BookId,
    string Title,
    string Author,
    string Isbn,
    bool IsAvailable);

public sealed record MemberDto(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt,
    int ActiveLoans,
    decimal OutstandingFines);

public sealed record LoanDto(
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

public sealed record BorrowLoanRequest(int MemberId, int BookId);

public sealed record BorrowLoanResult(
    int LoanId,
    int MemberId,
    int BookId,
    DateTime DueAt);

public sealed record ReturnLoanResult(
    int LoanId,
    int DaysLate,
    decimal FineAmount,
    DateTime ReturnedAt);

public sealed record PayFinesResult(int MemberId, decimal AmountPaid);
