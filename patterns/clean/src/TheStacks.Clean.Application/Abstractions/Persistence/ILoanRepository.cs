using TheStacks.Clean.Application.Models;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Application.Abstractions.Persistence;

public interface ILoanRepository
{
    Task<IReadOnlyList<LoanRecord>> ListAsync(int? memberId, CancellationToken cancellationToken = default);

    Task<Loan?> FindAsync(int loanId, CancellationToken cancellationToken = default);

    Task AddAsync(Loan loan, CancellationToken cancellationToken = default);

    Task<int> CountActiveAsync(int memberId, CancellationToken cancellationToken = default);

    Task<decimal> GetOutstandingFineTotalAsync(int memberId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Loan>> ListUnpaidReturnedFinesAsync(int memberId, CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, MemberLoanStats>> GetStatsAsync(CancellationToken cancellationToken = default);
}
