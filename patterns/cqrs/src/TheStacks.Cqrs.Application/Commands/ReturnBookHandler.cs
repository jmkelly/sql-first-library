using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Application.Commands;

/// <summary>
/// Loads the Loan aggregate with an update lock, lets it assess the fine, then
/// puts the Book aggregate back on the shelf in the same transaction.
/// </summary>
public sealed class ReturnBookHandler(
    ILoanRepository loans,
    IBookRepository books,
    ILibraryPolicyRepository policies,
    IUnitOfWork unitOfWork) : ICommandHandler<ReturnBookCommand, ReturnBookResult>
{
    public async Task<ReturnBookResult> HandleAsync(
        ReturnBookCommand command,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var loan = await loans.GetForUpdateAsync(command.LoanId, cancellationToken)
            ?? throw new EntityNotFoundException("Loan not found.");

        var policy = await policies.GetAsync(cancellationToken);
        var result = loan.Return(Clock.UtcNow(), policy.DailyFineRate);

        var book = await books.GetForUpdateAsync(loan.BookId, cancellationToken)
            ?? throw new EntityNotFoundException("Book not found.");

        book.MarkReturned();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new ReturnBookResult(loan.LoanId, result.DaysLate, result.FineAmount, result.ReturnedAt);
    }
}
