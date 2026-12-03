using Microsoft.EntityFrameworkCore;
using TheStacks.Layered.Domain.Entities;

namespace TheStacks.Layered.Infrastructure.Persistence;

/// <summary>
/// EF Core mapping for the layered demo. The model is deliberately plain:
/// business rules live in the application service, not in entities or here.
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

    public DbSet<LibrarySettings> LibrarySettings => Set<LibrarySettings>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books");
            entity.HasKey(book => book.BookId);
            entity.Property(book => book.Title).HasMaxLength(200).IsRequired();
            entity.Property(book => book.Author).HasMaxLength(120).IsRequired();
            entity.Property(book => book.Isbn).HasMaxLength(20).IsRequired();
            entity.HasIndex(book => book.Isbn)
                .IsUnique()
                .HasDatabaseName("UQ_Books_Isbn");
        });

        modelBuilder.Entity<Member>(entity =>
        {
            entity.ToTable("Members");
            entity.HasKey(member => member.MemberId);
            entity.Property(member => member.FullName).HasMaxLength(120).IsRequired();
            entity.Property(member => member.Email).HasMaxLength(200).IsRequired();
            entity.HasIndex(member => member.Email)
                .IsUnique()
                .HasDatabaseName("UQ_Members_Email");
        });

        modelBuilder.Entity<Loan>(entity =>
        {
            entity.ToTable("Loans");
            entity.HasKey(loan => loan.LoanId);
            entity.Ignore(loan => loan.State);

            entity.HasOne(loan => loan.Member)
                .WithMany()
                .HasForeignKey(loan => loan.MemberId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(loan => loan.Book)
                .WithMany()
                .HasForeignKey(loan => loan.BookId)
                .OnDelete(DeleteBehavior.Restrict);

            // The hard guarantee: a book can have at most one open loan, even
            // when two requests race past the availability check. SQLite
            // supports filtered/partial unique indexes.
            entity.HasIndex(loan => loan.BookId)
                .IsUnique()
                .HasFilter("[ReturnedAt] IS NULL")
                .HasDatabaseName("UX_Loans_ActiveBook");

            entity.HasIndex(loan => loan.MemberId)
                .HasFilter("[ReturnedAt] IS NULL")
                .HasDatabaseName("IX_Loans_ActiveMember");
        });

        modelBuilder.Entity<LibrarySettings>(entity =>
        {
            entity.ToTable(
                "LibrarySettings",
                table => table.HasCheckConstraint(
                    "CK_LibrarySettings_SingleRow",
                    "[SettingId] = 1"));

            entity.HasKey(settings => settings.SettingId);
            entity.Property(settings => settings.SettingId).ValueGeneratedNever();
        });
    }
}
