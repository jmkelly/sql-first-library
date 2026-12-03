using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Application.Models;

namespace TheStacks.Clean.Application.UseCases;

public sealed class PayFines(
    IMemberRepository members,
    ILoanRepository loans,
    IUnitOfWork unitOfWork)
{
    public async Task<PayFinesResult> ExecuteAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        _ = await members.FindAsync(memberId, cancellationToken)
            ?? throw new NotFoundException("Member not found.");

        var unpaid = await loans.ListUnpaidReturnedFinesAsync(memberId, cancellationToken);
        var amountPaid = unpaid.Sum(loan => loan.FineAmount);

        foreach (var loan in unpaid)
        {
            loan.MarkFinePaid();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new PayFinesResult(memberId, amountPaid);
    }
}
