using Microsoft.EntityFrameworkCore;

namespace TheStacks.Clean.Infrastructure.Persistence;

public sealed class LibraryDbContext(DbContextOptions<LibraryDbContext> options) : DbContext(options)
{
    public DbSet<Domain.Book> Books => Set<Domain.Book>();

    public DbSet<Domain.Member> Members => Set<Domain.Member>();

    public DbSet<Domain.Loan> Loans => Set<Domain.Loan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(LibraryDbContext).Assembly);
    }
}
