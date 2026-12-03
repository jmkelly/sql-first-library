using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using TheStacks.Clean.Domain;

namespace TheStacks.Clean.Infrastructure.Persistence.Configurations;

public sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        builder.ToTable("Members");

        builder.HasKey(member => member.MemberId);
        builder.Property(member => member.MemberId).ValueGeneratedOnAdd();

        builder.Property(member => member.FullName).HasMaxLength(120).IsRequired();
        builder.Property(member => member.Email).HasMaxLength(200).IsRequired();
        builder.Property(member => member.IsActive).IsRequired();
        builder.Property(member => member.JoinedAt)
            .HasConversion(UtcDateTimeConverter.Converter)
            .IsRequired();

        builder.HasIndex(member => member.Email).IsUnique().HasDatabaseName("UQ_Members_Email");
    }
}
