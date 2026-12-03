using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Application.ReadModels;

namespace TheStacks.Cqrs.Application.Queries;

public sealed record GetLoansQuery(int? MemberId) : IQuery<IReadOnlyList<LoanView>>;

/// <summary>
/// Delegates straight to the read model. The member filter is applied by the
/// Dapper query against read.LoanView.
/// </summary>
public sealed class GetLoansHandler(ILibraryReadModel readModel)
    : IQueryHandler<GetLoansQuery, IReadOnlyList<LoanView>>
{
    public Task<IReadOnlyList<LoanView>> HandleAsync(
        GetLoansQuery query,
        CancellationToken cancellationToken = default)
        => readModel.GetLoansAsync(query.MemberId, cancellationToken);
}
