using Microsoft.EntityFrameworkCore;

namespace TheStacks.ModularMonolith.Catalog;

/// <summary>
/// Owns the catalogue tables. SQLite has no schemas, so the module uses a
/// table prefix (Catalog*) rather than catalog.*. The context stays internal
/// and no other module is allowed to query its tables directly.
/// </summary>
internal sealed class CatalogDbContext : DbContext
{
    public CatalogDbContext(DbContextOptions<CatalogDbContext> options)
        : base(options)
    {
    }

    internal DbSet<Book> Books => Set<Book>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var book = modelBuilder.Entity<Book>();

        book.ToTable("CatalogBooks");
        book.HasKey(x => x.BookId);

        book.Property(x => x.Title)
            .HasMaxLength(200)
            .IsRequired();

        book.Property(x => x.Author)
            .HasMaxLength(120)
            .IsRequired();

        book.Property(x => x.Isbn)
            .HasMaxLength(20)
            .IsRequired();

        book.Property(x => x.IsAvailable)
            .IsRequired();

        book.HasIndex(x => x.Isbn)
            .IsUnique()
            .HasDatabaseName("UX_CatalogBooks_Isbn");
    }
}
