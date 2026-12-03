using TheStacks.Cqrs.Application.Abstractions;
using TheStacks.Cqrs.Application.ReadModels;

namespace TheStacks.Cqrs.Application.Queries;

public sealed record GetBooksQuery : IQuery<IReadOnlyList<BookView>>;

/// <summary>Delegates straight to the read model; no aggregate is loaded.</summary>
public sealed class GetBooksHandler(ILibraryReadModel readModel)
    : IQueryHandler<GetBooksQuery, IReadOnlyList<BookView>>
{
    public Task<IReadOnlyList<BookView>> HandleAsync(
        GetBooksQuery query,
        CancellationToken cancellationToken = default)
        => readModel.GetBooksAsync(cancellationToken);
}
