namespace TheStacks.ModularMonolith.Membership;

/// <summary>
/// The membership module's public contract. Lending checks eligibility through
/// this interface; the web composition root uses it for member details.
/// </summary>
public interface IMembershipModule
{
    Task<IReadOnlyList<MemberInfo>> GetMembersAsync(
        CancellationToken cancellationToken = default);

    Task<IReadOnlyDictionary<int, MemberInfo>> GetMembersByIdsAsync(
        IReadOnlyCollection<int> memberIds,
        CancellationToken cancellationToken = default);

    Task<MemberInfo?> GetMemberAsync(int memberId, CancellationToken cancellationToken = default);
}

public sealed record MemberInfo(
    int MemberId,
    string FullName,
    string Email,
    bool IsActive,
    DateTime JoinedAt);
