namespace TheStacks.Dapper.Web.Contracts;

/// <summary>Body of POST /api/loans. Binding is case-insensitive.</summary>
public sealed record BorrowRequest(int MemberId, int BookId);

/// <summary>201 body for a successful borrow.</summary>
public sealed record BorrowResult(int LoanId, int MemberId, int BookId, DateTime DueAt);

/// <summary>200 body for a successful return.</summary>
public sealed record ReturnResult(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);

/// <summary>200 body for paying a member's fines.</summary>
public sealed record PayFinesResult(int MemberId, decimal AmountPaid);
