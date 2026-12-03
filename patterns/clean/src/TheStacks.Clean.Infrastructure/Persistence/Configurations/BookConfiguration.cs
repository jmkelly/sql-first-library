using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence.Configurations;

public sealed class BookConfiguration : IEntityTypeConfiguration<Book>
{
    public void Configure(EntityTypeBuilder<Book> builder)
    {
        builder.ToTable("Books");

        builder.HasKey(book => book.BookId);
        builder.Property(book => book.BookId).ValueGeneratedOnAdd();

        builder.Property(book => book.Title).HasMaxLength(200).IsRequired();
        builder.Property(book => book.Author).HasMaxLength(120).IsRequired();
        builder.Property(book => book.Isbn).HasMaxLength(20).IsRequired();
        builder.Property(book => book.IsAvailable).IsRequired();

        builder.HasIndex(book => book.Isbn).IsUnique().HasDatabaseName("UQ_Books_Isbn");
    }
}
