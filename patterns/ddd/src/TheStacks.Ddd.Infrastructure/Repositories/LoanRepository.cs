using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Infrastructure.Persistence;

namespace TheStacks.Ddd.Infrastructure.Repositories;

public sealed class LoanRepository(StacksDddDbContext db) : ILoanRepository
{
    public Task<Loan?> GetAsync(LoanId id, CancellationToken cancellationToken = default) =>
        db.Loans.FirstOrDefaultAsync(loan => loan.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Loan>> GetUnpaidReturnedForMemberAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default) =>
        await db.Loans
            .Where(loan => loan.MemberId == memberId && loan.ReturnedAt != null && !loan.FinePaid)
            .ToListAsync(cancellationToken);

    public void Add(Loan loan) => db.Loans.Add(loan);
}
