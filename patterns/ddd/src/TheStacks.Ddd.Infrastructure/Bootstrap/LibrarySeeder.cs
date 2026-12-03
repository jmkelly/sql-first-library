using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Members;
using TheStacks.Ddd.Infrastructure.Persistence;

namespace TheStacks.Ddd.Infrastructure.Bootstrap;

/// <summary>
/// Creates the fixed demo catalogue and register once. The database is never
/// dropped; missing rows are added by their natural keys.
/// </summary>
public static class LibrarySeeder
{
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

    public static async Task SeedAsync(StacksDddDbContext db, CancellationToken cancellationToken = default)
    {
        var existingIsbns = await db.Books
            .AsNoTracking()
            .Select(book => book.Isbn)
            .ToListAsync(cancellationToken);

        foreach (var (title, author, isbn) in SeedBooks)
        {
            if (!existingIsbns.Contains(isbn, StringComparer.Ordinal))
            {
                db.Books.Add(Book.Register(title, author, isbn));
            }
        }

        var existingMembers = await db.Members
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        var joinedAt = DateTime.UtcNow;

        foreach (var (fullName, email, isActive) in SeedMembers)
        {
            if (!existingMembers.Any(member => string.Equals(member.Email.Value, email, StringComparison.OrdinalIgnoreCase)))
            {
                db.Members.Add(Member.Register(fullName, new Email(email), isActive, joinedAt));
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
