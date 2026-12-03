using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Exceptions;
using TheStacks.Clean.Application.Models;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Application.UseCases;

/// <summary>
/// The borrow flow. The transaction is opened before the first read so the
/// persistence adapter can take SQLite's write lock up front; the second of two
/// concurrent borrows therefore sees the first loan rather than a stale shelf.
/// </summary>
public sealed class BorrowBook(
    IBookRepository books,
    IMemberRepository members,
    ILoanRepository loans,
    IUnitOfWork unitOfWork,
    IClock clock,
    LibraryPolicy policy)
{
    public async Task<BorrowBookResult> ExecuteAsync(
        int memberId,
        int bookId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(cancellationToken);

        var member = await members.FindAsync(memberId, cancellationToken)
            ?? throw new NotFoundException("Member not found.");
        member.EnsureActive();

        var book = await books.FindAsync(bookId, cancellationToken)
            ?? throw new NotFoundException("Book not found.");
        book.EnsureAvailable();

        var activeLoans = await loans.CountActiveAsync(memberId, cancellationToken);
        if (activeLoans >= policy.MaxActiveLoans)
        {
            throw new RuleViolationException("Member has reached the active loan limit.");
        }

        var outstandingFines = await loans.GetOutstandingFineTotalAsync(memberId, cancellationToken);
        if (outstandingFines > 0m)
        {
            throw new RuleViolationException("Member has unpaid fines.");
        }

        var now = clock.UtcNow;
        var loan = Loan.Create(memberId, bookId, now, policy);
        book.MarkBorrowed();
        await loans.AddAsync(loan, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);

        return new BorrowBookResult(loan.LoanId, memberId, bookId, loan.DueAt);
    }
}
