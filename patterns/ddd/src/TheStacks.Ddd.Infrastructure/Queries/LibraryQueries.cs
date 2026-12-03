using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.ReadModels;
using TheStacks.Ddd.Infrastructure.Persistence;

namespace TheStacks.Ddd.Infrastructure.Queries;

/// <summary>Read projections over the persisted aggregates; no IQueryable escapes.</summary>
public sealed class LibraryQueries(StacksDddDbContext db, TimeProvider clock) : ILibraryQueries
{
    public async Task<IReadOnlyList<BookView>> GetBooksAsync(CancellationToken cancellationToken = default)
    {
        var books = await db.Books
            .AsNoTracking()
            .OrderBy(book => book.Title)
            .ToListAsync(cancellationToken);

        return books
            .Select(book => new BookView(
                book.Id.Value,
                book.Title,
                book.Author,
                book.Isbn,
                book.IsAvailable))
            .ToList();
    }

    public async Task<IReadOnlyList<MemberView>> GetMembersAsync(CancellationToken cancellationToken = default)
    {
        var members = await db.Members
            .AsNoTracking()
            .OrderBy(member => member.FullName)
            .ToListAsync(cancellationToken);

        var loans = await db.Loans
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return members
            .Select(member =>
            {
                var memberLoans = loans.Where(loan => loan.MemberId == member.Id).ToList();
                var outstanding = memberLoans
                    .Where(loan => loan.ReturnedAt is not null && !loan.FinePaid)
                    .Sum(loan => loan.Fine.Amount);

                return new MemberView(
                    member.Id.Value,
                    member.FullName,
                    member.Email.Value,
                    member.IsActive,
                    AsUtc(member.JoinedAt),
                    memberLoans.Count(loan => loan.ReturnedAt is null),
                    outstanding);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<LoanView>> GetLoansAsync(
        MemberId? memberId,
        CancellationToken cancellationToken = default)
    {
        var query = db.Loans.AsNoTracking().AsQueryable();

        if (memberId is { } id)
        {
            query = query.Where(loan => loan.MemberId == id);
        }

        var loans = await query
            .OrderByDescending(loan => loan.BorrowedAt)
            .ThenByDescending(loan => loan.Id)
            .ToListAsync(cancellationToken);

        var members = await db.Members
            .AsNoTracking()
            .ToDictionaryAsync(member => member.Id, member => member.FullName, cancellationToken);

        var books = await db.Books
            .AsNoTracking()
            .ToDictionaryAsync(book => book.Id, book => book.Title, cancellationToken);

        var now = clock.GetUtcNow().UtcDateTime;

        return loans
            .Select(loan => new LoanView(
                loan.Id.Value,
                loan.MemberId.Value,
                members.TryGetValue(loan.MemberId, out var memberName) ? memberName : "Unknown",
                loan.BookId.Value,
                books.TryGetValue(loan.BookId, out var bookTitle) ? bookTitle : "Unknown",
                AsUtc(loan.BorrowedAt),
                AsUtc(loan.DueAt.Value),
                loan.ReturnedAt is { } returnedAt ? AsUtc(returnedAt) : null,
                loan.Fine.Amount,
                loan.FinePaid,
                loan.ReturnedAt is null ? loan.DueAt.DaysLateAt(now) : 0))
            .ToList();
    }

    public async Task<BorrowingStanding> GetBorrowingStandingAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default)
    {
        var activeLoans = await db.Loans
            .AsNoTracking()
            .CountAsync(loan => loan.MemberId == memberId && loan.ReturnedAt == null, cancellationToken);

        var unpaidLoans = await db.Loans
            .AsNoTracking()
            .Where(loan => loan.MemberId == memberId && loan.ReturnedAt != null && !loan.FinePaid)
            .ToListAsync(cancellationToken);

        var outstanding = unpaidLoans.Aggregate(
            Money.Zero,
            (total, loan) => total + loan.Fine);

        return new BorrowingStanding(activeLoans, outstanding);
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
