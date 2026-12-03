using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Application.Models;

namespace TheStacks.Clean.Application.UseCases;

public sealed class GetMembers(IMemberRepository members, ILoanRepository loans)
{
    public async Task<IReadOnlyList<MemberDto>> ExecuteAsync(CancellationToken cancellationToken = default)
    {
        var items = await members.ListAsync(cancellationToken);
        var stats = await loans.GetStatsAsync(cancellationToken);

        return items
            .Select(member =>
            {
                stats.TryGetValue(member.MemberId, out var memberStats);
                return new MemberDto(
                    member.MemberId,
                    member.FullName,
                    member.Email,
                    member.IsActive,
                    member.JoinedAt,
                    memberStats?.ActiveLoans ?? 0,
                    memberStats?.OutstandingFines ?? 0m);
            })
            .ToArray();
    }
}
