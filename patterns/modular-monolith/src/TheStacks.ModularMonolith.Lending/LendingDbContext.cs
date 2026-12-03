using Microsoft.EntityFrameworkCore;

namespace TheStacks.ModularMonolith.Lending;

/// <summary>
/// Owns the Lending* tables: the loan ledger, fine columns and policy row.
/// There are no foreign keys or joins into the catalogue or membership
/// tables; those modules are reached through their contracts.
/// </summary>
internal sealed class LendingDbContext : DbContext
{
    public LendingDbContext(DbContextOptions<LendingDbContext> options)
        : base(options)
    {
    }

    internal DbSet<Loan> Loans => Set<Loan>();

    internal DbSet<LibrarySettings> Settings => Set<LibrarySettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var loan = modelBuilder.Entity<Loan>();

        loan.ToTable("LendingLoans");
        loan.HasKey(x => x.LoanId);

        loan.Property(x => x.MemberId).IsRequired();
        loan.Property(x => x.BookId).IsRequired();
        loan.Property(x => x.BorrowedAt).IsRequired();
        loan.Property(x => x.DueAt).IsRequired();
        loan.Property(x => x.ReturnedAt);
        loan.Property(x => x.FineAmount).IsRequired();
        loan.Property(x => x.FinePaid).IsRequired();

        // A partial unique index is SQLite's final guard against two active
        // loans for one book, even if two requests race.
        loan.HasIndex(x => x.BookId)
            .IsUnique()
            .HasFilter("\"ReturnedAt\" IS NULL")
            .HasDatabaseName("UX_LendingLoans_ActiveBook");

        loan.HasIndex(x => x.MemberId)
            .HasFilter("\"ReturnedAt\" IS NULL")
            .HasDatabaseName("IX_LendingLoans_ActiveMember");

        var settings = modelBuilder.Entity<LibrarySettings>();

        settings.ToTable("LendingLibrarySettings");
        settings.HasKey(x => x.SettingId);
        settings.Property(x => x.LoanPeriodDays).IsRequired();
        settings.Property(x => x.MaxActiveLoans).IsRequired();
        settings.Property(x => x.DailyFineRate).IsRequired();
    }
}
