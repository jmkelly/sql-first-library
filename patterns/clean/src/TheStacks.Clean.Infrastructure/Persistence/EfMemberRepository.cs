using Microsoft.EntityFrameworkCore;
using TheStacks.Clean.Application.Abstractions.Persistence;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence;

public sealed class EfMemberRepository(LibraryDbContext db) : IMemberRepository
{
    public async Task<IReadOnlyList<Member>> ListAsync(CancellationToken cancellationToken = default) =>
        await db.Members
            .AsNoTracking()
            .OrderBy(member => member.FullName)
            .ToListAsync(cancellationToken);

    public Task<Member?> FindAsync(int memberId, CancellationToken cancellationToken = default) =>
        db.Members.SingleOrDefaultAsync(member => member.MemberId == memberId, cancellationToken);
}
