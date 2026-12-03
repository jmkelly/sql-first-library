using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Models;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Application.UseCases;

public sealed class GetLoans(ILoanRepository loans, IClock clock)
{
    public async Task<IReadOnlyList<LoanDto>> ExecuteAsync(
        int? memberId = null,
        CancellationToken cancellationToken = default)
    {
        var records = await loans.ListAsync(memberId, cancellationToken);
        var now = clock.UtcNow;

        return records
            .Select(loan => new LoanDto(
                loan.LoanId,
                loan.MemberId,
                loan.MemberName,
                loan.BookId,
                loan.BookTitle,
                loan.BorrowedAt,
                loan.DueAt,
                loan.ReturnedAt,
                loan.FineAmount,
                loan.FinePaid,
                Loan.CalculateDaysOverdue(loan.DueAt, loan.ReturnedAt, now)))
            .ToArray();
    }
}
