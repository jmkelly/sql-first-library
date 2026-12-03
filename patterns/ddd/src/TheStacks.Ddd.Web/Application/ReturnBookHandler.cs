using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Web.Contracts;

namespace TheStacks.Ddd.Web.Application;

public sealed class ReturnBookHandler(
    IUnitOfWork unitOfWork,
    ILoanRepository loans,
    IBookRepository books,
    TimeProvider clock)
{
    public async Task<ReturnReceipt> HandleAsync(
        LoanId loanId,
        CancellationToken cancellationToken = default)
    {
        var outcome = await unitOfWork.ExecuteAsync(async (transaction, token) =>
        {
            await transaction.LockLoanAsync(loanId, token);

            var loan = await loans.GetAsync(loanId, token)
                ?? throw new LoanNotFoundException();

            var returned = loan.Return(clock.GetUtcNow().UtcDateTime);

            var book = await books.GetAsync(loan.BookId, token)
                ?? throw new BookNotFoundException();
            book.MarkReturned();

            return (LoanId: loan.Id.Value, Returned: returned);
        }, cancellationToken);

        return new ReturnReceipt(
            outcome.LoanId,
            outcome.Returned.DaysLate,
            outcome.Returned.Fine.Amount,
            outcome.Returned.ReturnedAt);
    }
}
