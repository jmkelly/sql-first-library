namespace TheStacks.Clean.Application.Models;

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

/// <summary>
/// The read model produced by the loan query port. It carries joined names but
/// leaves the clock-dependent overdue calculation to the use case.
/// </summary>
public sealed record LoanRecord(
    int LoanId,
    int MemberId,
    string MemberName,
    int BookId,
    string BookTitle,
    DateTime BorrowedAt,
    DateTime DueAt,
    DateTime? ReturnedAt,
    decimal FineAmount,
    bool FinePaid);
