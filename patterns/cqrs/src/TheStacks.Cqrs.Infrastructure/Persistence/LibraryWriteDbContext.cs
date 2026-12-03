using Microsoft.EntityFrameworkCore;
using TheStacks.Cqrs.Domain;

namespace TheStacks.Cqrs.Infrastructure.Persistence;

/// <summary>
/// The write model only. Queries never use this context: the read side has its
/// own Dapper implementation over the SQLite views.
/// </summary>
public sealed class LibraryWriteDbContext(DbContextOptions<LibraryWriteDbContext> options)
    : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();

    public DbSet<Book> Books => Set<Book>();

    public DbSet<Loan> Loans => Set<Loan>();

    public DbSet<LibraryPolicy> LibrarySettings => Set<LibraryPolicy>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Member>(entity =>
        {
            entity.ToTable("Members");
            entity.HasKey(member => member.MemberId);
            entity.Property(member => member.FullName)
                .HasMaxLength(120)
                .IsRequired();
            entity.Property(member => member.Email)
                .HasMaxLength(200)
                .IsRequired();
            entity.HasIndex(member => member.Email)
                .IsUnique()
                .HasDatabaseName("UQ_Members_Email");
        });

        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books");
            entity.HasKey(book => book.BookId);
            entity.Property(book => book.Title)
                .HasMaxLength(200)
                .IsRequired();
            entity.Property(book => book.Author)
                .HasMaxLength(120)
                .IsRequired();
            entity.Property(book => book.Isbn)
                .HasMaxLength(20)
                .IsRequired();
            entity.HasIndex(book => book.Isbn)
                .IsUnique()
                .HasDatabaseName("UQ_Books_Isbn");
        });

        modelBuilder.Entity<Loan>(entity =>
        {
            entity.ToTable("Loans", table =>
            {
                table.HasCheckConstraint("CK_Loans_DueAfterBorrowed", "DueAt > BorrowedAt");
                table.HasCheckConstraint("CK_Loans_FineAmount", "FineAmount >= 0");
            });

            entity.HasKey(loan => loan.LoanId);

            entity.HasOne<Member>()
                .WithMany()
                .HasForeignKey(loan => loan.MemberId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne<Book>()
                .WithMany()
                .HasForeignKey(loan => loan.BookId)
                .OnDelete(DeleteBehavior.Restrict);

            // Rule 3's database backstop. SQLite supports partial indexes, so the
            // uniqueness applies only while ReturnedAt is NULL.
            entity.HasIndex(loan => loan.BookId)
                .IsUnique()
                .HasFilter("ReturnedAt IS NULL")
                .HasDatabaseName("UX_Loans_ActiveBook");

            entity.HasIndex(loan => loan.MemberId)
                .HasFilter("ReturnedAt IS NULL")
                .HasDatabaseName("IX_Loans_ActiveMember");
        });

        modelBuilder.Entity<LibraryPolicy>(entity =>
        {
            entity.ToTable("LibrarySettings", table =>
            {
                table.HasCheckConstraint("CK_LibrarySettings_SingleRow", "SettingId = 1");
                table.HasCheckConstraint("CK_LibrarySettings_LoanPeriodDays", "LoanPeriodDays > 0");
                table.HasCheckConstraint("CK_LibrarySettings_MaxActiveLoans", "MaxActiveLoans > 0");
                table.HasCheckConstraint("CK_LibrarySettings_DailyFineRate", "DailyFineRate >= 0");
            });

            entity.HasKey(policy => policy.SettingId);
            entity.Property(policy => policy.SettingId).ValueGeneratedNever();
        });
    }
}
