using Microsoft.EntityFrameworkCore;
using TheStacks.Ddd.Domain.Catalog;
using TheStacks.Ddd.Domain.Lending;
using TheStacks.Ddd.Domain.Members;

namespace TheStacks.Ddd.Infrastructure.Persistence;

/// <summary>
/// EF Core persists aggregates whole. Value objects are mapped with value
/// converters; there are no anemic row DTOs in the write model.
/// </summary>
public sealed class StacksDddDbContext(DbContextOptions<StacksDddDbContext> options) : DbContext(options)
{
    public DbSet<Member> Members => Set<Member>();

    public DbSet<Book> Books => Set<Book>();

    public DbSet<Loan> Loans => Set<Loan>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Member>(entity =>
        {
            entity.ToTable("Members");
            entity.HasKey(member => member.Id);

            entity.Property(member => member.Id)
                .HasColumnName("MemberId")
                .HasConversion(id => id.Value, value => new MemberId(value))
                .ValueGeneratedOnAdd();

            entity.Property(member => member.FullName)
                .HasMaxLength(120)
                .IsRequired();

            entity.Property(member => member.Email)
                .HasColumnName("Email")
                .HasMaxLength(200)
                .HasConversion(email => email.Value, value => new Email(value))
                .IsRequired();

            entity.HasIndex(member => member.Email)
                .IsUnique()
                .HasDatabaseName("UQ_Members_Email");

            entity.Property(member => member.IsActive).IsRequired();

            entity.Property(member => member.JoinedAt)
                .HasConversion<UtcDateTimeConverter>()
                .IsRequired();
        });

        modelBuilder.Entity<Book>(entity =>
        {
            entity.ToTable("Books");
            entity.HasKey(book => book.Id);

            entity.Property(book => book.Id)
                .HasColumnName("BookId")
                .HasConversion(id => id.Value, value => new BookId(value))
                .ValueGeneratedOnAdd();

            entity.Property(book => book.Title).HasMaxLength(200).IsRequired();
            entity.Property(book => book.Author).HasMaxLength(120).IsRequired();

            entity.Property(book => book.Isbn)
                .HasColumnName("Isbn")
                .HasMaxLength(20)
                .IsRequired();

            entity.HasIndex(book => book.Isbn)
                .IsUnique()
                .HasDatabaseName("UQ_Books_Isbn");

            entity.Property(book => book.IsAvailable).IsRequired();
        });

        modelBuilder.Entity<Loan>(entity =>
        {
            entity.ToTable("Loans");
            entity.HasKey(loan => loan.Id);

            entity.Property(loan => loan.Id)
                .HasColumnName("LoanId")
                .HasConversion(id => id.Value, value => new LoanId(value))
                .ValueGeneratedOnAdd();

            entity.Property(loan => loan.MemberId)
                .HasColumnName("MemberId")
                .HasConversion(id => id.Value, value => new MemberId(value))
                .IsRequired();

            entity.Property(loan => loan.BookId)
                .HasColumnName("BookId")
                .HasConversion(id => id.Value, value => new BookId(value))
                .IsRequired();

            entity.Property(loan => loan.BorrowedAt)
                .HasConversion<UtcDateTimeConverter>()
                .IsRequired();

            entity.Property(loan => loan.DueAt)
                .HasColumnName("DueAt")
                .HasConversion(due => due.Value, value => new DueDate(value))
                .IsRequired();

            entity.Property(loan => loan.ReturnedAt);

            entity.Property(loan => loan.Fine)
                .HasColumnName("FineAmount")
                .HasConversion(fine => fine.Amount, value => new Money(value))
                .IsRequired();

            entity.Property(loan => loan.FinePaid).IsRequired();

            // The database refuses a second active loan for a book even if two
            // requests somehow pass the row lock and availability check.
            entity.HasIndex(loan => loan.BookId)
                .IsUnique()
                .HasFilter("\"ReturnedAt\" IS NULL")
                .HasDatabaseName("UX_Loans_ActiveBook");

            entity.HasIndex(loan => loan.MemberId)
                .HasDatabaseName("IX_Loans_MemberId");
        });
    }
}
