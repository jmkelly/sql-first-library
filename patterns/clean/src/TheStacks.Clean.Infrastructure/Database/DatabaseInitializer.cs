using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using TheStacks.Clean.Application.Abstractions;
using TheStacks.Clean.Domain;
using TheStacks.Clean.Infrastructure.Persistence;

namespace TheStacks.Clean.Infrastructure.Database;

/// <summary>
/// Creates the SQLite schema and seeds the demo catalogue. Both operations are
/// idempotent: an existing database survives restarts and is never dropped.
/// </summary>
public sealed class DatabaseInitializer(
    LibraryDbContext db,
    SqliteDatabase database,
    IClock clock,
    ILogger<DatabaseInitializer> logger)
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        var created = await db.Database.EnsureCreatedAsync(cancellationToken);

        var seeded = false;

        if (!await db.Books.AnyAsync(cancellationToken))
        {
            db.Books.AddRange(
                new Book("The Pragmatic Programmer", "Andrew Hunt & David Thomas", "978-0201616224"),
                new Book("Designing Data-Intensive Applications", "Martin Kleppmann", "978-1449373320"),
                new Book("Clean Code", "Robert C. Martin", "978-0132350884"),
                new Book("The Mythical Man-Month", "Frederick P. Brooks Jr.", "978-0201835953"),
                new Book("Refactoring", "Martin Fowler", "978-0134757599"),
                new Book("Working Effectively with Legacy Code", "Michael C. Feathers", "978-0131177055"),
                new Book("Domain-Driven Design", "Eric Evans", "978-0321125217"),
                new Book("SQL Server Query Tuning and Optimization", "Benjamin Nevarez", "978-1803242620"));

            seeded = true;
        }

        if (!await db.Members.AnyAsync(cancellationToken))
        {
            var now = clock.UtcNow;

            db.Members.AddRange(
                new Member("Ada Lovelace", "ada@example.com", true, now),
                new Member("Grace Hopper", "grace@example.com", true, now),
                new Member("Alan Turing", "alan@example.com", false, now));

            seeded = true;
        }

        if (seeded)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        if (created)
        {
            logger.LogInformation("Created the SQLite schema for {Database}.", database.DatabasePath);
        }

        logger.LogInformation(
            "SQLite database {DatabasePath} is ready (seed applied: {Seeded}).",
            database.DatabasePath,
            seeded);
    }
}
