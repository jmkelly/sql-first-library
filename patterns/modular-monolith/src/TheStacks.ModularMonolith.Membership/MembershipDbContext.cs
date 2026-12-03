using Microsoft.EntityFrameworkCore;

namespace TheStacks.ModularMonolith.Membership;

/// <summary>
/// Owns the membership tables. SQLite has no schemas, so the module uses the
/// Membership* table prefix and keeps this context internal.
/// </summary>
internal sealed class MembershipDbContext : DbContext
{
    public MembershipDbContext(DbContextOptions<MembershipDbContext> options)
        : base(options)
    {
    }

    internal DbSet<Member> Members => Set<Member>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var member = modelBuilder.Entity<Member>();

        member.ToTable("MembershipMembers");
        member.HasKey(x => x.MemberId);

        member.Property(x => x.FullName)
            .HasMaxLength(120)
            .IsRequired();

        member.Property(x => x.Email)
            .HasMaxLength(200)
            .IsRequired();

        member.Property(x => x.IsActive)
            .IsRequired();

        member.Property(x => x.JoinedAt)
            .IsRequired();

        member.HasIndex(x => x.Email)
            .IsUnique()
            .HasDatabaseName("UX_MembershipMembers_Email");
    }
}
