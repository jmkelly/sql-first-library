using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Application.ReadModels;

namespace TheStacks.Cqrs.Application.Queries;

public sealed record GetMembersQuery : IQuery<IReadOnlyList<MemberView>>;

/// <summary>Delegates straight to the read model; no aggregate is loaded.</summary>
public sealed class GetMembersHandler(ILibraryReadModel readModel)
    : IQueryHandler<GetMembersQuery, IReadOnlyList<MemberView>>
{
    public Task<IReadOnlyList<MemberView>> HandleAsync(
        GetMembersQuery query,
        CancellationToken cancellationToken = default)
        => readModel.GetMembersAsync(cancellationToken);
}
