namespace TheStacks.Clean.Application.Models;

public sealed record BorrowBookResult(int LoanId, int MemberId, int BookId, DateTime DueAt);

public sealed record ReturnBookResult(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);

public sealed record PayFinesResult(int MemberId, decimal AmountPaid);
