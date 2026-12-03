using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Application.Abstractions;
using TheStacks.Layered.Domain.Entities;
using TheStacks.Layered.Infrastructure.Persistence;

namespace TheStacks.Layered.Infrastructure.Repositories;

public sealed class EfMemberRepository : IMemberRepository
{
    private readonly LibraryDbContext _db;

    public EfMemberRepository(LibraryDbContext db)
    {
        _db = db;
    }

    public async Task<IReadOnlyList<Member>> GetAllAsync(
        CancellationToken cancellationToken = default) =>
        await _db.Members
            .AsNoTracking()
            .OrderBy(member => member.FullName)
            .ToListAsync(cancellationToken);

    public Task<Member?> GetForUpdateAsync(
        int memberId,
        CancellationToken cancellationToken = default) =>
        _db.Members.SingleOrDefaultAsync(
            member => member.MemberId == memberId,
            cancellationToken);
}
