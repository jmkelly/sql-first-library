using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TheStacks.ModularMonolith.Membership;

public static class MembershipModuleRegistration
{
    private const string CreateTablesSql = """
        CREATE TABLE IF NOT EXISTS MembershipMembers
        (
            MemberId INTEGER NOT NULL CONSTRAINT PK_MembershipMembers PRIMARY KEY AUTOINCREMENT,
            FullName TEXT    NOT NULL,
            Email    TEXT    NOT NULL,
            IsActive INTEGER NOT NULL,
            JoinedAt TEXT    NOT NULL
        );

        CREATE UNIQUE INDEX IF NOT EXISTS UX_MembershipMembers_Email
            ON MembershipMembers (Email);
        """;

    private static readonly (string FullName, string Email, bool IsActive)[] SeedMembers =
    [
        ("Ada Lovelace", "ada@example.com", true),
        ("Grace Hopper", "grace@example.com", true),
        ("Alan Turing", "alan@example.com", false)
    ];

    public static IServiceCollection AddMembershipModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<MembershipDbContext>((provider, options) =>
            options.UseSqlite(connectionString(provider)));

        services.AddScoped<IMembershipModule, MembershipModule>();

        return services;
    }

    /// <summary>
    /// Creates the membership tables idempotently and seeds the three members.
    /// The explicit CREATE TABLE IF NOT EXISTS is required because a shared
    /// SQLite file defeats a second EnsureCreated call.
    /// </summary>
    public static async Task InitializeMembershipModuleAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MembershipDbContext>();

        await db.Database.ExecuteSqlRawAsync(CreateTablesSql, cancellationToken);
        await SeedAsync(db, cancellationToken);
    }

    private static async Task SeedAsync(
        MembershipDbContext db,
        CancellationToken cancellationToken)
    {
        var existingEmails = (await db.Members
                .AsNoTracking()
                .Select(x => x.Email)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var joinedAt = DateTime.UtcNow;
        var missing = SeedMembers
            .Where(seed => !existingEmails.Contains(seed.Email))
            .Select(seed => new Member
            {
                FullName = seed.FullName,
                Email = seed.Email,
                IsActive = seed.IsActive,
                JoinedAt = joinedAt
            })
            .ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        db.Members.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
    }
}
