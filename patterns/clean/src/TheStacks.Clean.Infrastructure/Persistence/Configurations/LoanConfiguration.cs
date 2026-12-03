using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence.Configurations;

public sealed class LoanConfiguration : IEntityTypeConfiguration<Loan>
{
    public void Configure(EntityTypeBuilder<Loan> builder)
    {
        builder.ToTable("Loans");

        builder.HasKey(loan => loan.LoanId);
        builder.Property(loan => loan.LoanId).ValueGeneratedOnAdd();

        builder.Property(loan => loan.BorrowedAt)
            .HasConversion(UtcDateTimeConverter.Converter)
            .IsRequired();
        builder.Property(loan => loan.DueAt)
            .HasConversion(UtcDateTimeConverter.Converter)
            .IsRequired();
        builder.Property(loan => loan.ReturnedAt)
            .HasConversion(UtcDateTimeConverter.NullableConverter);

        builder.Property(loan => loan.FineAmount).HasPrecision(8, 2).IsRequired();
        builder.Property(loan => loan.FinePaid).IsRequired();

        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(loan => loan.MemberId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Book>()
            .WithMany()
            .HasForeignKey(loan => loan.BookId)
            .OnDelete(DeleteBehavior.Restrict);

        // SQLite's partial index is the final guard: at most one active loan
        // per book, even if two writers somehow reached the insert.
        builder.HasIndex(loan => loan.BookId)
            .IsUnique()
            .HasFilter("\"ReturnedAt\" IS NULL")
            .HasDatabaseName("UX_Loans_ActiveBook");

        builder.HasIndex(loan => loan.MemberId)
            .HasFilter("\"ReturnedAt\" IS NULL")
            .HasDatabaseName("IX_Loans_ActiveMember");

        builder.Ignore(loan => loan.IsActive);
    }
}
