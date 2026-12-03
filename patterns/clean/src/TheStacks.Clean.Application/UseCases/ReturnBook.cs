using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Application.Models;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Application.UseCases;

public sealed class ReturnBook(
    IBookRepository books,
    ILoanRepository loans,
    IUnitOfWork unitOfWork,
    IClock clock,
    LibraryPolicy policy)
{
    public async Task<ReturnBookResult> ExecuteAsync(
        int loanId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var loan = await loans.FindAsync(loanId, cancellationToken)
            ?? throw new NotFoundException("Loan not found.");

        var result = loan.Return(clock.UtcNow, policy.DailyFineRate);

        var book = await books.FindAsync(loan.BookId, cancellationToken)
            ?? throw new NotFoundException("Book not found.");
        book.MarkReturned();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ReturnBookResult(
            result.LoanId,
            result.DaysLate,
            result.FineAmount,
            result.ReturnedAt);
    }
}
