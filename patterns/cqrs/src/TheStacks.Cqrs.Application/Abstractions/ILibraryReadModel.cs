using TheStacks.Cqrs.Application.ReadModels;

namespace TheStacks.Cqrs.Application.Abstractions;

/// <summary>
/// The read side. Implementations query a denormalised projection, never the
/// write aggregates and never through EF Core's tracking model.
/// </summary>
public interface ILibraryReadModel
{
    Task<IReadOnlyList<BookView>> GetBooksAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<MemberView>> GetMembersAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<LoanView>> GetLoansAsync(int? memberId, CancellationToken cancellationToken = default);
}
