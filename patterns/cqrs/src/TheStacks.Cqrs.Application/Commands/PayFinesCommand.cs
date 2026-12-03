namespace TheStacks.Cqrs.Application.Commands;

public sealed record PayFinesCommand(int MemberId) : Abstractions.ICommand<PayFinesResult>;

public sealed record PayFinesResult(int MemberId, decimal AmountPaid);
