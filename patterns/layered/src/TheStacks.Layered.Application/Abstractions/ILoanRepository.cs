using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Application.Abstractions;

public interface ILoanRepository
{
    Task<IReadOnlyList<Loan>> GetAllAsync(
        int? memberId,
        CancellationToken cancellationToken = default);

    Task<Loan?> GetForUpdateAsync(int loanId, CancellationToken cancellationToken = default);

    Task<int> CountActiveForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Loan>> GetUnpaidReturnedForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default);

    Task AddAsync(Loan loan, CancellationToken cancellationToken = default);
}
