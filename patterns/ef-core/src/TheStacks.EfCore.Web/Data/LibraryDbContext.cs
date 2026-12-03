using Microsoft.EntityFrameworkCore;
using TheStacks.EfCore.Web.Models;

namespace TheStacks.EfCore.Web.Data;

/// <summary>
/// The whole persistence model. There are no aggregates or value objects:
/// EF Core tracks these anemic entities and the service layer applies the rules.
/// </summary>
public sealed class LibraryDbContext : DbContext
{
    public LibraryDbContext(DbContextOptions<LibraryDbContext> options)
        : base(options)
    {
    }

    public DbSet<Book> Books => Set<Book>();

    public DbSet<Member> Members => Set<Member>();

    public DbSet<Loan> Loans => Set<Loan>();

    public DbSet<LibrarySetting> LibrarySettings => Set<LibrarySetting>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books");
            entity.HasKey(book => book.BookId);
            entity.Property(book => book.Title).HasMaxLength(200).IsRequired();
            entity.Property(book => book.Author).HasMaxLength(120).IsRequired();
            entity.Property(book => book.Isbn).HasMaxLength(20).IsRequired();
            entity.HasIndex(book => book.Isbn).IsUnique();
            entity.Property(book => book.IsAvailable).HasDefaultValue(true);
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.ToTable("Members");
            entity.HasKey(member => member.MemberId);
            entity.Property(member => member.FullName).HasMaxLength(120).IsRequired();
            entity.Property(member => member.Email).HasMaxLength(200).IsRequired();
            entity.HasIndex(member => member.Email).IsUnique();
            entity.Property(member => member.IsActive).HasDefaultValue(true);
        });

        modelBuilder.Entity<LibrarySetting>(entity =>
        {
            entity.ToTable("LibrarySettings");
            entity.HasKey(setting => setting.SettingId);
            entity.Property(setting => setting.SettingId).ValueGeneratedNever();

            // SQLite has no decimal type. REAL keeps LINQ aggregates such as
            // SUM(FineAmount) translatable; the values here are 0.50 steps.
            entity.Property(setting => setting.DailyFineRate).HasConversion<double>();
        });

        modelBuilder.Entity<Loan>(entity =>
        {
            entity.ToTable("Loans");
            entity.HasKey(loan => loan.LoanId);
            entity.Property(loan => loan.FineAmount)
                .HasConversion<double>()
                .HasDefaultValue(0m);
            entity.Property(loan => loan.FinePaid).HasDefaultValue(false);

            entity.HasOne(loan => loan.Member)
                .WithMany(member => member.Loans)
                .HasForeignKey(loan => loan.MemberId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(loan => loan.Book)
                .WithMany(book => book.Loans)
                .HasForeignKey(loan => loan.BookId)
                .OnDelete(DeleteBehavior.Restrict);

            // The database is the final guard: a book can only have one active loan.
            entity.HasIndex(loan => loan.BookId)
                .HasFilter("\"ReturnedAt\" IS NULL")
                .IsUnique()
                .HasDatabaseName("UX_Loans_ActiveBook");

            entity.HasIndex(loan => loan.MemberId)
                .HasFilter("\"ReturnedAt\" IS NULL")
                .HasDatabaseName("IX_Loans_ActiveMember");
        });
    }
}
