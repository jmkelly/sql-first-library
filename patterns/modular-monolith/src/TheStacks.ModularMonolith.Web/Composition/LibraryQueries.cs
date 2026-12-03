using TheStacks.ModularMonolith.Catalog;
using TheStacks.ModularMonolith.Lending;
using TheStacks.ModularMonolith.Membership;
using TheStacks.ModularMonolith.Web.Contracts;

namespace TheStacks.ModularMonolith.Web.Composition;

/// <summary>
/// The composition root is the one place allowed to combine module contracts.
/// It never joins across module tables: each module supplies its own slice,
/// and the response is assembled from those contracts in memory.
/// </summary>
public sealed class LibraryQueries
{
    private readonly ICatalogModule _catalog;
    private readonly IMembershipModule _membership;
    private readonly ILendingModule _lending;

    public LibraryQueries(
        ICatalogModule catalog,
        IMembershipModule membership,
        ILendingModule lending)
    {
        _catalog = catalog;
        _membership = membership;
        _lending = lending;
    }

    public async Task<IReadOnlyList<BookResponse>> GetBooksAsync(
        CancellationToken cancellationToken = default)
    {
        var books = await _catalog.GetBooksAsync(cancellationToken);

        return books
            .Select(book => new BookResponse(
                book.BookId,
                book.Title,
                book.Author,
                book.Isbn,
                book.IsAvailable))
            .ToArray();
    }

    public async Task<IReadOnlyList<MemberResponse>> GetMembersAsync(
        CancellationToken cancellationToken = default)
    {
        var members = await _membership.GetMembersAsync(cancellationToken);

        var summaries = await _lending.GetMemberSummariesAsync(
            members.Select(member => member.MemberId).ToArray(),
            cancellationToken);

        return members
            .Select(member =>
            {
                var summary = summaries.GetValueOrDefault(member.MemberId);
                return new MemberResponse(
                    member.MemberId,
                    member.FullName,
                    member.Email,
                    member.IsActive,
                    member.JoinedAt,
                    summary?.ActiveLoans ?? 0,
                    summary?.OutstandingFines ?? 0m);
            })
            .ToArray();
    }

    public async Task<IReadOnlyList<LoanResponse>> GetLoansAsync(
        int? memberId = null,
        CancellationToken cancellationToken = default)
    {
        var loans = await _lending.GetLoansAsync(memberId, cancellationToken);

        var memberIds = loans.Select(loan => loan.MemberId).Distinct().ToArray();
        var bookIds = loans.Select(loan => loan.BookId).Distinct().ToArray();

        var members = await _membership.GetMembersByIdsAsync(memberIds, cancellationToken);
        var books = await _catalog.GetBooksByIdsAsync(bookIds, cancellationToken);

        return loans
            .Select(loan => new LoanResponse(
                loan.LoanId,
                loan.MemberId,
                members.GetValueOrDefault(loan.MemberId)?.FullName ?? "Unknown member",
                loan.BookId,
                books.GetValueOrDefault(loan.BookId)?.Title ?? "Unknown book",
                loan.BorrowedAt,
                loan.DueAt,
                loan.ReturnedAt,
                loan.FineAmount,
                loan.FinePaid,
                loan.DaysOverdue))
            .ToArray();
    }
}
