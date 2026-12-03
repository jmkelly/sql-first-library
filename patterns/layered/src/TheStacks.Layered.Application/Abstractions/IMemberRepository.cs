using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Application.Abstractions;

public interface IMemberRepository
{
    Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Reads a member inside the caller's immediate write transaction, which
    /// serializes concurrent borrows on the member's loans.
    /// </summary>
    Task<Member?> GetForUpdateAsync(int memberId, CancellationToken cancellationToken = default);
}
