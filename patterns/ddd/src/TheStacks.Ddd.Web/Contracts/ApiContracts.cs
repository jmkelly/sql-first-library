namespace TheStacks.Ddd.Web.Contracts;

public sealed record BorrowRequest(int MemberId, int BookId);

public sealed record BorrowReceipt(int LoanId, int MemberId, int BookId, DateTime DueAt);

public sealed record ReturnReceipt(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);

public sealed record PayFinesReceipt(int MemberId, decimal AmountPaid);
