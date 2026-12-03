using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Application.Abstractions.Persistence;

public interface IMemberRepository
{
    Task<IReadOnlyList<Member>> ListAsync(CancellationToken cancellationToken = default);

    Task<Member?> FindAsync(int memberId, CancellationToken cancellationToken = default);
}
