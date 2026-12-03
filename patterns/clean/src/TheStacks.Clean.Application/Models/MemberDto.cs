namespace TheStacks.Clean.Application.Models;

public sealed record MemberDto(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt,
    int ActiveLoans,
    decimal OutstandingFines);

public sealed record MemberLoanStats(int ActiveLoans, decimal OutstandingFines);
