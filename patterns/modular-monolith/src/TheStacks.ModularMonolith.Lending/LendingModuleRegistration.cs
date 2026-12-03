using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TheStacks.ModularMonolith.Lending;

public static class LendingModuleRegistration
{
    private const string CreateTablesSql = """
        CREATE TABLE IF NOT EXISTS LendingLoans
        (
            LoanId     INTEGER NOT NULL CONSTRAINT PK_LendingLoans PRIMARY KEY AUTOINCREMENT,
            MemberId   INTEGER NOT NULL,
            BookId     INTEGER NOT NULL,
            BorrowedAt TEXT    NOT NULL,
            DueAt      TEXT    NOT NULL,
            ReturnedAt TEXT    NULL,
            FineAmount TEXT    NOT NULL,
            FinePaid   INTEGER NOT NULL
        );

        CREATE UNIQUE INDEX IF NOT EXISTS UX_LendingLoans_ActiveBook
            ON LendingLoans (BookId)
            WHERE ReturnedAt IS NULL;

        CREATE INDEX IF NOT EXISTS IX_LendingLoans_ActiveMember
            ON LendingLoans (MemberId)
            WHERE ReturnedAt IS NULL;

        CREATE TABLE IF NOT EXISTS LendingLibrarySettings
        (
            SettingId      INTEGER NOT NULL CONSTRAINT PK_LendingLibrarySettings PRIMARY KEY,
            LoanPeriodDays INTEGER NOT NULL,
            MaxActiveLoans INTEGER NOT NULL,
            DailyFineRate  TEXT    NOT NULL
        );
        """;

    public static IServiceCollection AddLendingModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<LendingDbContext>((provider, options) =>
            options.UseSqlite(connectionString(provider)));

        services.AddScoped<ILendingModule, LendingModule>();

        return services;
    }

    /// <summary>
    /// Creates the lending tables idempotently and seeds the policy row. The
    /// script also creates the partial unique active-loan index, which is the
    /// database-level concurrency guard.
    /// </summary>
    public static async Task InitializeLendingModuleAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<LendingDbContext>();

        await db.Database.ExecuteSqlRawAsync(CreateTablesSql, cancellationToken);
        await SeedAsync(db, cancellationToken);
    }

    private static async Task SeedAsync(
        LendingDbContext db,
        CancellationToken cancellationToken)
    {
        var exists = await db.Settings
            .AsNoTracking()
            .AnyAsync(x => x.SettingId == 1, cancellationToken);

        if (exists)
        {
            return;
        }

        db.Settings.Add(new LibrarySettings());
        await db.SaveChangesAsync(cancellationToken);
    }
}
