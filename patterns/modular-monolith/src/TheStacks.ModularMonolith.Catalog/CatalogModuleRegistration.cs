using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace TheStacks.ModularMonolith.Catalog;

public static class CatalogModuleRegistration
{
    private const string CreateTablesSql = """
        CREATE TABLE IF NOT EXISTS CatalogBooks
        (
            BookId      INTEGER NOT NULL CONSTRAINT PK_CatalogBooks PRIMARY KEY AUTOINCREMENT,
            Title       TEXT    NOT NULL,
            Author      TEXT    NOT NULL,
            Isbn        TEXT    NOT NULL,
            IsAvailable INTEGER NOT NULL
        );

        CREATE UNIQUE INDEX IF NOT EXISTS UX_CatalogBooks_Isbn
            ON CatalogBooks (Isbn);
        """;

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

    public static IServiceCollection AddCatalogModule(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<CatalogDbContext>((provider, options) =>
            options.UseSqlite(connectionString(provider)));

        services.AddScoped<ICatalogModule, CatalogModule>();

        return services;
    }

    /// <summary>
    /// Creates the catalogue module's own tables idempotently, then seeds the
    /// eight books. Each module runs its own CREATE TABLE IF NOT EXISTS script:
    /// EF Core's database-wide EnsureCreated only initialises a shared SQLite
    /// file once, so relying on it for three contexts would skip two modules.
    /// </summary>
    public static async Task InitializeCatalogModuleAsync(
        this IServiceProvider services,
        CancellationToken cancellationToken = default)
    {
        await using var scope = services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();

        await db.Database.ExecuteSqlRawAsync(CreateTablesSql, cancellationToken);
        await SeedAsync(db, cancellationToken);
    }

    private static async Task SeedAsync(
        CatalogDbContext db,
        CancellationToken cancellationToken)
    {
        var existingIsbns = (await db.Books
                .AsNoTracking()
                .Select(x => x.Isbn)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var missing = SeedBooks
            .Where(seed => !existingIsbns.Contains(seed.Isbn))
            .Select(seed => new Book
            {
                Title = seed.Title,
                Author = seed.Author,
                Isbn = seed.Isbn,
                IsAvailable = true
            })
            .ToArray();

        if (missing.Length == 0)
        {
            return;
        }

        db.Books.AddRange(missing);
        await db.SaveChangesAsync(cancellationToken);
    }
}
