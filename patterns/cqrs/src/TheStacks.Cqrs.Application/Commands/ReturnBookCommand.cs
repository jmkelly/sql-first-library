namespace TheStacks.Cqrs.Application.Commands;

public sealed record ReturnBookCommand(int LoanId) : Abstractions.ICommand<ReturnBookResult>;

public sealed record ReturnBookResult(int LoanId, int DaysLate, decimal FineAmount, DateTime ReturnedAt);
