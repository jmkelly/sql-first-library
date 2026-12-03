using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using TheStacks.EfCore.Web.Models;

namespace TheStacks.EfCore.Web.Data;

/// <summary>
/// Creates the SQLite schema when missing and inserts the fixed demo data.
/// Every step is idempotent; the database file is never deleted or recreated
/// on start-up.
/// </summary>
public static class DatabaseInitializer
{
    public const string DatabaseName = "StacksEfCore";

    private static readonly (string Title, string Author, string Isbn)[] SeedBooks =
    [
        ("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224"),
        ("Designing Data-Intensive Applications", "Martin Kleppmann", "978-1449373320"),
        ("Clean Code", "Robert C. Martin", "978-0132350884"),
        ("The Mythical Man-Month", "Frederick P. Brooks Jr.", "978-0201835953"),
        ("Refactoring", "Martin Fowler", "978-0134757599"),
        ("Working Effectively with Legacy Code", "Michael C. Feathers", "978-0131177055"),
        ("Domain-Driven Design", "Eric Evans", "978-0321125217"),
        ("SQL Server Query Tuning and Optimization", "Benjamin Nevarez", "978-1803242620")
    ];

    private static readonly (string FullName, string Email, bool IsActive)[] SeedMembers =
    [
        ("Ada Lovelace", "ada@example.com", true),
        ("Grace Hopper", "grace@example.com", true),
        ("Alan Turing", "alan@example.com", false)
    ];

    public static async Task InitializeAsync(
        LibraryDbContext db,
        CancellationToken cancellationToken = default)
    {
        // EnsureCreated creates the SQLite file and its model tables. If the
        // file exists but has no tables, create the model tables too.
        var created = await db.Database.EnsureCreatedAsync(cancellationToken);
        if (!created)
        {
            var creator = db.Database.GetService<IRelationalDatabaseCreator>();
            if (!await creator.HasTablesAsync(cancellationToken))
            {
                await creator.CreateTablesAsync(cancellationToken);
            }
        }

        // Keep the partial unique index even when the file predates this model.
        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "UX_Loans_ActiveBook"
                ON "Loans" ("BookId")
                WHERE "ReturnedAt" IS NULL;
            """,
            cancellationToken);

        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE INDEX IF NOT EXISTS "IX_Loans_ActiveMember"
                ON "Loans" ("MemberId")
                WHERE "ReturnedAt" IS NULL;
            """,
            cancellationToken);

        await SeedAsync(db, cancellationToken);
    }

    private static async Task SeedAsync(LibraryDbContext db, CancellationToken cancellationToken)
    {
        var existingIsbns = (await db.Books
            .Select(book => book.Isbn)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in SeedBooks)
        {
            if (existingIsbns.Contains(seed.Isbn))
            {
                continue;
            }

            db.Books.Add(new Book
            {
                Title = seed.Title,
                Author = seed.Author,
                Isbn = seed.Isbn,
                IsAvailable = true
            });
        }

        var existingEmails = (await db.Members
            .Select(member => member.Email)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in SeedMembers)
        {
            if (existingEmails.Contains(seed.Email))
            {
                continue;
            }

            db.Members.Add(new Member
            {
                FullName = seed.FullName,
                Email = seed.Email,
                IsActive = seed.IsActive,
                JoinedAt = DateTime.UtcNow
            });
        }

        if (!await db.LibrarySettings.AnyAsync(
                setting => setting.SettingId == 1,
                cancellationToken))
        {
            db.LibrarySettings.Add(new LibrarySetting
            {
                SettingId = 1,
                LoanPeriodDays = 14,
                MaxActiveLoans = 3,
                DailyFineRate = 0.50m
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
