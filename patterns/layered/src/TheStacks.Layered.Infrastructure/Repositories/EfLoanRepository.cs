using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Domain.Entities;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Infrastructure.Repositories;

public sealed class EfLoanRepository : ILoanRepository
{
    private readonly LibraryDbContext _db;

    public EfLoanRepository(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Loan>> GetAllAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        var query = _db.Loans
            .AsNoTracking()
            .Include(loan => loan.Member)
            .Include(loan => loan.Book)
            .AsQueryable();

        if (memberId is not null)
        {
            query = query.Where(loan => loan.MemberId == memberId.Value);
        }

        return await query
            .OrderByDescending(loan => loan.BorrowedAt)
            .ThenByDescending(loan => loan.LoanId)
            .ToListAsync(cancellationToken);
    }

    public Task<Loan?> GetForUpdateAsync(
        int loanId,
        CancellationToken cancellationToken = default) =>
        _db.Loans.SingleOrDefaultAsync(
            loan => loan.LoanId == loanId,
            cancellationToken);

    public Task<int> CountActiveForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default) =>
        _db.Loans.CountAsync(
            loan => loan.MemberId == memberId && loan.ReturnedAt == null,
            cancellationToken);

    public async Task<IReadOnlyList<Loan>> GetUnpaidReturnedForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default) =>
        await _db.Loans
            .Where(loan =>
                loan.MemberId == memberId
                && loan.ReturnedAt != null
                && !loan.FinePaid)
            .ToListAsync(cancellationToken);

    public Task AddAsync(Loan loan, CancellationToken cancellationToken = default) =>
        _db.Loans.AddAsync(loan, cancellationToken).AsTask();
}
