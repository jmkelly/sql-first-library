namespace TheStacks.Cqrs.Application.Commands;

public sealed record BorrowBookCommand(int MemberId, int BookId) : Abstractions.ICommand<BorrowBookResult>;

public sealed record BorrowBookResult(int LoanId, int MemberId, int BookId, DateTime DueAt);
