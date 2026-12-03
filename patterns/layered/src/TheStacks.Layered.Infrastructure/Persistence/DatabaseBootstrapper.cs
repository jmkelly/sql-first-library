using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Infrastructure.Persistence;

/// <summary>
/// Creates the SQLite file/schema on first start and seeds the shared demo data
/// idempotently. The database is never dropped or recreated here.
/// </summary>
public static class DatabaseBootstrapper
{
    public const string DatabaseName = "StacksLayered";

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
        await db.Database.EnsureCreatedAsync(cancellationToken);
        await SeedAsync(db, cancellationToken);
    }

    /// <summary>
    /// SQLite does not create parent directories. The app's data directory and
    /// the test temporary directory are created before EnsureCreated runs.
    /// </summary>
    public static void EnsureDataDirectory(string connectionString)
    {
        var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;

        if (string.IsNullOrWhiteSpace(dataSource)
            || dataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var directory = Path.GetDirectoryName(Path.GetFullPath(dataSource));
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }
    }

    private static async Task SeedAsync(
        LibraryDbContext db,
        CancellationToken cancellationToken)
    {
        var existingIsbns = (await db.Books
                .Select(book => book.Isbn)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var seed in SeedBooks)
        {
            if (!existingIsbns.Add(seed.Isbn))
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

        var joinedAt = DateTime.UtcNow;

        foreach (var seed in SeedMembers)
        {
            if (!existingEmails.Add(seed.Email))
            {
                continue;
            }

            db.Members.Add(new Member
            {
                FullName = seed.FullName,
                Email = seed.Email,
                IsActive = seed.IsActive,
                JoinedAt = joinedAt
            });
        }

        if (!await db.LibrarySettings.AnyAsync(
                settings => settings.SettingId == 1,
                cancellationToken))
        {
            db.LibrarySettings.Add(new LibrarySettings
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
