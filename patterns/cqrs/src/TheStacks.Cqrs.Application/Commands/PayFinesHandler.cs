using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Application.Commands;

/// <summary>
/// The Member aggregate coordinates payment: it receives the member's returned,
/// unpaid loans and marks each one paid, returning the total settled.
/// </summary>
public sealed class PayFinesHandler(
    IMemberRepository members,
    ILoanRepository loans,
    IUnitOfWork unitOfWork) : ICommandHandler<PayFinesCommand, PayFinesResult>
{
    public async Task<PayFinesResult> HandleAsync(
        PayFinesCommand command,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var member = await members.GetForUpdateAsync(command.MemberId, cancellationToken)
            ?? throw new EntityNotFoundException("Member not found.");

        var unpaidLoans = await loans.GetUnpaidReturnedFinesForUpdateAsync(
            member.MemberId,
            cancellationToken);

        var amountPaid = member.SettleFines(unpaidLoans);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PayFinesResult(member.MemberId, amountPaid);
    }
}
