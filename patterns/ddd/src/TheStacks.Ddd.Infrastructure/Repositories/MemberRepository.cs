using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Domain.Repositories;
using TheStacks.Ddd.Infrastructure.Persistence;

namespace TheStacks.Ddd.Infrastructure.Repositories;

public sealed class MemberRepository(StacksDddDbContext db) : IMemberRepository
{
    public Task<Member?> GetAsync(MemberId id, CancellationToken cancellationToken = default) =>
        db.Members.FirstOrDefaultAsync(member => member.Id == id, cancellationToken);

    public void Add(Member member) => db.Members.Add(member);
}
