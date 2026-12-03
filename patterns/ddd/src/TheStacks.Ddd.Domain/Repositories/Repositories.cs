using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Domain.Repositories;

/// <summary>
/// Persists and rehydrates whole aggregates. There is deliberately no
/// IQueryable anywhere on this boundary; read shapes live on <see cref="ILibraryQueries"/>.
/// </summary>
public interface IMemberRepository
{
    Task<Member?> GetAsync(MemberId id, CancellationToken cancellationToken = default);

    void Add(Member member);
}

public interface IBookRepository
{
    Task<Book?> GetAsync(BookId id, CancellationToken cancellationToken = default);

    void Add(Book book);
}

public interface ILoanRepository
{
    Task<Loan?> GetAsync(LoanId id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Loan>> GetUnpaidReturnedForMemberAsync(
        MemberId memberId,
        CancellationToken cancellationToken = default);

    void Add(Loan loan);
}

public interface IUnitOfWork
{
    /// <summary>
    /// Runs the operation in a serializable transaction, locks the rows the
    /// operation names, saves aggregate changes, commits, then dispatches the
    /// domain events recorded by those aggregates.
    /// </summary>
    Task<T> ExecuteAsync<T>(
        Func<ITransactionContext, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken = default);
}

public interface ITransactionContext
{
    Task LockMemberAsync(MemberId memberId, CancellationToken cancellationToken = default);

    Task LockBookAsync(BookId bookId, CancellationToken cancellationToken = default);

    Task LockLoanAsync(LoanId loanId, CancellationToken cancellationToken = default);
}
