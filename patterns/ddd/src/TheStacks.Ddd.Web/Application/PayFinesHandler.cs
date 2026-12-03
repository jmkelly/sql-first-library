using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Web.Contracts;

namespace TheStacks.Ddd.Web.Application;

public sealed class PayFinesHandler(
    IUnitOfWork unitOfWork,
    IMemberRepository members,
    ILoanRepository loans,
    TimeProvider clock)
{
    public async Task<PayFinesReceipt> HandleAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default)
    {
        var outcome = await unitOfWork.ExecuteAsync(async (transaction, token) =>
        {
            await transaction.LockMemberAsync(memberId, token);

            var member = await members.GetAsync(memberId, token)
                ?? throw new MemberNotFoundException();

            var unpaidLoans = await loans.GetUnpaidReturnedForMemberAsync(memberId, token);
            var paidAt = clock.GetUtcNow().UtcDateTime;

            var total = Money.Zero;
            foreach (var loan in unpaidLoans)
            {
                total += loan.PayFine();
            }

            member.RecordFinesPaid(total, paidAt);

            return (MemberId: member.Id.Value, Total: total);
        }, cancellationToken);

        return new PayFinesReceipt(outcome.MemberId, outcome.Total.Amount);
    }
}
