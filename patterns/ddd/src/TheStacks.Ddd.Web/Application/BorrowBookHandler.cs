using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.ReadModels;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Web.Contracts;

namespace TheStacks.Ddd.Web.Application;

/// <summary>
/// Orchestrates the Borrow use case: lock, rehydrate, ask the aggregates,
/// persist, and let the unit of work dispatch the recorded event.
/// </summary>
public sealed class BorrowBookHandler(
    IUnitOfWork unitOfWork,
    IMemberRepository members,
    IBookRepository books,
    ILoanRepository loans,
    ILibraryQueries queries,
    TimeProvider clock)
{
    public async Task<BorrowReceipt> HandleAsync(
        MemberId memberId,
        BookId bookId,
        CancellationToken cancellationToken = default)
    {
        var loan = await unitOfWork.ExecuteAsync(async (transaction, token) =>
        {
            await transaction.LockMemberAsync(memberId, token);
            await transaction.LockBookAsync(bookId, token);

            var member = await members.GetAsync(memberId, token)
                ?? throw new MemberNotFoundException();

            var book = await books.GetAsync(bookId, token)
                ?? throw new BookNotFoundException();

            var standing = await queries.GetBorrowingStandingAsync(memberId, token);

            member.EnsureCanBorrow(standing.ActiveLoans, standing.OutstandingFines);
            book.MarkBorrowed();

            var borrowed = Loan.Borrow(memberId, bookId, clock.GetUtcNow().UtcDateTime);
            loans.Add(borrowed);
            return borrowed;
        }, cancellationToken);

        return new BorrowReceipt(
            loan.Id.Value,
            loan.MemberId.Value,
            loan.BookId.Value,
            loan.DueAt.Value);
    }
}
