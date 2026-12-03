using Microsoft.EntityFrameworkCore;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Models;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence;

public sealed class EfLoanRepository(LibraryDbContext db) : ILoanRepository
{
    public async Task<IReadOnlyList<LoanRecord>> ListAsync(
        int? memberId,
        CancellationToken cancellationToken = default)
    {
        var query =
            from loan in db.Loans.AsNoTracking()
            join member in db.Members.AsNoTracking() on loan.MemberId equals member.MemberId
            join book in db.Books.AsNoTracking() on loan.BookId equals book.BookId
            where memberId == null || loan.MemberId == memberId
            orderby loan.BorrowedAt descending
            select new LoanRecord(
                loan.LoanId,
                loan.MemberId,
                member.FullName,
                loan.BookId,
                book.Title,
                loan.BorrowedAt,
                loan.DueAt,
                loan.ReturnedAt,
                loan.FineAmount,
                loan.FinePaid);

        return await query.ToListAsync(cancellationToken);
    }

    public Task<Loan?> FindAsync(int loanId, CancellationToken cancellationToken = default) =>
        db.Loans.SingleOrDefaultAsync(loan => loan.LoanId == loanId, cancellationToken);

    public async Task AddAsync(Loan loan, CancellationToken cancellationToken = default) =>
        await db.Loans.AddAsync(loan, cancellationToken);

    public Task<int> CountActiveAsync(int memberId, CancellationToken cancellationToken = default) =>
        db.Loans.CountAsync(
            loan => loan.MemberId == memberId && loan.ReturnedAt == null,
            cancellationToken);

    public async Task<decimal> GetOutstandingFineTotalAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        // SQLite cannot SUM/compare decimal values server-side (EF stores them
        // as TEXT). The demo's fine rows are few, so the sum is done in memory.
        var fines = await db.Loans
            .AsNoTracking()
            .Where(loan => loan.MemberId == memberId
                && loan.ReturnedAt != null
                && !loan.FinePaid)
            .Select(loan => loan.FineAmount)
            .ToListAsync(cancellationToken);

        return fines.Sum();
    }

    public async Task<IReadOnlyList<Loan>> ListUnpaidReturnedFinesAsync(
        int memberId,
        CancellationToken cancellationToken = default) =>
        await db.Loans
            .Where(loan => loan.MemberId == memberId
                && loan.ReturnedAt != null
                && !loan.FinePaid)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyDictionary<int, MemberLoanStats>> GetStatsAsync(
        CancellationToken cancellationToken = default)
    {
        var rows = await db.Loans
            .AsNoTracking()
            .Where(loan => loan.ReturnedAt == null || !loan.FinePaid)
            .Select(loan => new { loan.MemberId, loan.ReturnedAt, loan.FineAmount, loan.FinePaid })
            .ToListAsync(cancellationToken);

        return rows
            .GroupBy(row => row.MemberId)
            .ToDictionary(
                group => group.Key,
                group => new MemberLoanStats(
                    group.Count(row => row.ReturnedAt == null),
                    group
                        .Where(row => row.ReturnedAt != null && !row.FinePaid)
                        .Sum(row => row.FineAmount)));
    }
}
