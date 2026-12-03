using Microsoft.EntityFrameworkCore;

namespace TheStacks.ModularMonolith.Membership;

internal sealed class MembershipModule : IMembershipModule
{
    private readonly MembershipDbContext _db;

    public MembershipModule(MembershipDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<MemberInfo>> GetMembersAsync(
        CancellationToken cancellationToken = default)
    {
        var members = await _db.Members
            .AsNoTracking()
            .OrderBy(x => x.FullName)
            .ToListAsync(cancellationToken);

        return members.Select(ToInfo).ToArray();
    }

    public async Task<IReadOnlyDictionary<int, MemberInfo>> GetMembersByIdsAsync(
        IReadOnlyCollection<int> memberIds,
        CancellationToken cancellationToken = default)
    {
        if (memberIds.Count == 0)
        {
            return new Dictionary<int, MemberInfo>();
        }

        var members = await _db.Members
            .AsNoTracking()
            .Where(x => memberIds.Contains(x.MemberId))
            .ToListAsync(cancellationToken);

        return members.ToDictionary(x => x.MemberId, ToInfo);
    }

    public async Task<MemberInfo?> GetMemberAsync(
        int memberId,
        CancellationToken cancellationToken = default)
    {
        var member = await _db.Members
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.MemberId == memberId, cancellationToken);

        return member is null ? null : ToInfo(member);
    }

    private static MemberInfo ToInfo(Member member) =>
        new(
            member.MemberId,
            member.FullName,
            member.Email,
            member.IsActive,
            DateTime.SpecifyKind(member.JoinedAt, DateTimeKind.Utc));
}
