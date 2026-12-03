using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Application.Commands;

/// <summary>
/// Rule order follows the reference implementation: member exists, member active,
/// book exists, book available, active-loan limit, unpaid fines.
/// The member and book rows are locked for the duration of the transaction, and a
/// filtered unique index on active loans is the database backstop.
/// </summary>
public sealed class BorrowBookHandler(
    IMemberRepository members,
    IBookRepository books,
    ILoanRepository loans,
    ILibraryPolicyRepository policies,
    IUnitOfWork unitOfWork) : ICommandHandler<BorrowBookCommand, BorrowBookResult>
{
    public async Task<BorrowBookResult> HandleAsync(
        BorrowBookCommand command,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var member = await members.GetForUpdateAsync(command.MemberId, cancellationToken)
            ?? throw new EntityNotFoundException("Member not found.");

        member.EnsureActive();

        var book = await books.GetForUpdateAsync(command.BookId, cancellationToken)
            ?? throw new EntityNotFoundException("Book not found.");

        book.MarkBorrowed();

        var policy = await policies.GetAsync(cancellationToken);
        var activeLoans = await loans.CountActiveLoansAsync(member.MemberId, cancellationToken);
        var outstandingFines = await loans.GetOutstandingFineBalanceAsync(member.MemberId, cancellationToken);

        member.EnsureCanBorrow(activeLoans, outstandingFines, policy.MaxActiveLoans);

        var now = Clock.UtcNow();
        var loan = Loan.Borrow(member.MemberId, book.BookId, now, policy.LoanPeriodDays);

        loans.Add(loan);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new BorrowBookResult(loan.LoanId, loan.MemberId, loan.BookId, loan.DueAt);
    }
}
