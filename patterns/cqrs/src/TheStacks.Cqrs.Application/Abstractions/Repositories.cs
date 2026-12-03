using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Application.Abstractions;

public interface IMemberRepository
{
    /// <summary>
    /// Loads the member with an update lock so concurrent borrows for the same
    /// member serialize on the member row.
    /// </summary>
    Task<Member?> GetForUpdateAsync(int memberId, CancellationToken cancellationToken = default);
}

public interface IBookRepository
{
    /// <summary>
    /// Loads the book with an update lock so two concurrent borrows of the same
    /// book serialize on the book row.
    /// </summary>
    Task<Book?> GetForUpdateAsync(int bookId, CancellationToken cancellationToken = default);
}

public interface ILoanRepository
{
    Task<Loan?> GetForUpdateAsync(int loanId, CancellationToken cancellationToken = default);

    Task<int> CountActiveLoansAsync(int memberId, CancellationToken cancellationToken = default);

    Task<decimal> GetOutstandingFineBalanceAsync(int memberId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Loan>> GetUnpaidReturnedFinesForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default);

    void Add(Loan loan);
}

public interface ILibraryPolicyRepository
{
    Task<LibraryPolicy> GetAsync(CancellationToken cancellationToken = default);
}
