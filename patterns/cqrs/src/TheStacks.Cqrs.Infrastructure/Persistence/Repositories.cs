using Microsoft.EntityFrameworkCore;
using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Infrastructure.Persistence;

/// <summary>
/// Aggregate repositories. SQLite has no row-level locks: command handlers open
/// an IMMEDIATE transaction before loading anything, so a writer owns the SQLite
/// write lock from the first read and cannot interleave with another command.
/// </summary>
public sealed class MemberRepository(LibraryWriteDbContext db) : IMemberRepository
{
    public async Task<Member?> GetForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        return await db.Members.SingleOrDefaultAsync(
            member => member.MemberId == memberId,
            cancellationToken);
    }
}

public sealed class BookRepository(LibraryWriteDbContext db) : IBookRepository
{
    public async Task<Book?> GetForUpdateAsync(
        int bookId,
        CancellationToken cancellationToken = default)
    {
        return await db.Books.SingleOrDefaultAsync(
            book => book.BookId == bookId,
            cancellationToken);
    }
}

public sealed class LoanRepository(LibraryWriteDbContext db) : ILoanRepository
{
    public async Task<Loan?> GetForUpdateAsync(
        int loanId,
        CancellationToken cancellationToken = default)
    {
        return await db.Loans.SingleOrDefaultAsync(
            loan => loan.LoanId == loanId,
            cancellationToken);
    }

    public Task<int> CountActiveLoansAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        return db.Loans.CountAsync(
            loan => loan.MemberId == memberId && loan.ReturnedAt == null,
            cancellationToken);
    }

    public async Task<decimal> GetOutstandingFineBalanceAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        // SQLite has no decimal aggregate support; read the few fine values and
        // add them on the application side instead of rounding through a double.
        var amounts = await db.Loans
            .AsNoTracking()
            .Where(loan => loan.MemberId == memberId
                && loan.ReturnedAt != null
                && !loan.FinePaid)
            .Select(loan => loan.FineAmount)
            .ToListAsync(cancellationToken);

        return amounts.Sum();
    }

    public async Task<IReadOnlyList<Loan>> GetUnpaidReturnedFinesForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        return await db.Loans
            .Where(loan => loan.MemberId == memberId
                && loan.ReturnedAt != null
                && !loan.FinePaid)
            .ToListAsync(cancellationToken);
    }

    public void Add(Loan loan) => db.Loans.Add(loan);
}

public sealed class LibraryPolicyRepository(LibraryWriteDbContext db) : ILibraryPolicyRepository
{
    public async Task<LibraryPolicy> GetAsync(CancellationToken cancellationToken = default)
    {
        return await db.LibrarySettings
            .AsNoTracking()
            .SingleOrDefaultAsync(cancellationToken)
            ?? LibraryPolicy.Default;
    }
}
