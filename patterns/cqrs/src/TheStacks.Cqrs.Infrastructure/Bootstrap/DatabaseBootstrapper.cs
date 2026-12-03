using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using TheStacks.Cqrs.Domain;
using TheStacks.Cqrs.Infrastructure.Persistence;
using TheStacks.Cqrs.Infrastructure.ReadModel;

namespace TheStacks.Cqrs.Infrastructure.Bootstrap;

/// <summary>
/// Creates the SQLite file when missing, lets EF Core create the write tables,
/// installs/refreshes the read views and seeds the demo idempotently.
/// The database file is never dropped on startup.
/// </summary>
public static class DatabaseBootstrapper
{
    public const string LogicalDatabaseName = "StacksCqrs";

    public static async Task<string> InitializeAsync(
        string databasePath,
        CancellationToken cancellationToken = default)
    {
        var directory = Path.GetDirectoryName(databasePath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = databasePath,
            Pooling = true
        }.ToString();

        var options = new DbContextOptionsBuilder<LibraryWriteDbContext>()
            .UseSqlite(connectionString)
            .Options;

        await using var db = new LibraryWriteDbContext(options);
        await db.Database.EnsureCreatedAsync(cancellationToken);

        // WAL lets readers continue while a command holds the write lock.
        await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;", cancellationToken);

        await CreateReadViewsAsync(db, cancellationToken);
        await SeedAsync(db, cancellationToken);

        return connectionString;
    }

    private static async Task CreateReadViewsAsync(
        LibraryWriteDbContext db,
        CancellationToken cancellationToken)
    {
        await db.Database.ExecuteSqlRawAsync(ReadViewSql.DropViews, cancellationToken);
        await db.Database.ExecuteSqlRawAsync(ReadViewSql.CreateBookView, cancellationToken);
        await db.Database.ExecuteSqlRawAsync(ReadViewSql.CreateMemberView, cancellationToken);
        await db.Database.ExecuteSqlRawAsync(ReadViewSql.CreateLoanView, cancellationToken);
    }

    private static async Task SeedAsync(
        LibraryWriteDbContext db,
        CancellationToken cancellationToken)
    {
        if (!await db.LibrarySettings.AnyAsync(cancellationToken))
        {
            db.LibrarySettings.Add(LibraryPolicy.Default);
        }

        if (!await db.Books.AnyAsync(cancellationToken))
        {
            db.Books.AddRange(
                new Book(
                    "The Pragmatic Programmer",
                    "Andrew Hunt & David Thomas",
                    "978-0201616224",
                    isAvailable: true),
                new Book(
                    "Designing Data-Intensive Applications",
                    "Martin Kleppmann",
                    "978-1449373320",
                    isAvailable: true),
                new Book(
                    "Clean Code",
                    "Robert C. Martin",
                    "978-0132350884",
                    isAvailable: true),
                new Book(
                    "The Mythical Man-Month",
                    "Frederick P. Brooks Jr.",
                    "978-0201835953",
                    isAvailable: true),
                new Book(
                    "Refactoring",
                    "Martin Fowler",
                    "978-0134757599",
                    isAvailable: true),
                new Book(
                    "Working Effectively with Legacy Code",
                    "Michael C. Feathers",
                    "978-0131177055",
                    isAvailable: true),
                new Book(
                    "Domain-Driven Design",
                    "Eric Evans",
                    "978-0321125217",
                    isAvailable: true),
                new Book(
                    "SQL Server Query Tuning and Optimization",
                    "Benjamin Nevarez",
                    "978-1803242620",
                    isAvailable: true));
        }

        if (!await db.Members.AnyAsync(cancellationToken))
        {
            var joinedAt = Clock.UtcNow();

            db.Members.AddRange(
                new Member("Ada Lovelace", "ada@example.com", isActive: true, joinedAt),
                new Member("Grace Hopper", "grace@example.com", isActive: true, joinedAt),
                new Member("Alan Turing", "alan@example.com", isActive: false, joinedAt));
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
