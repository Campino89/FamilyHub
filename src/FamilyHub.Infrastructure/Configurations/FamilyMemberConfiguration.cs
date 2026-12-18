using FamilyHub.Domain.Families;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FamilyHub.Infrastructure.Configurations;

public sealed class FamilyMemberConfiguration : IEntityTypeConfiguration<FamilyMember>
{
    public void Configure(EntityTypeBuilder<FamilyMember> builder)
    {
        builder.ToTable("FamilyMembers");
        builder.HasKey(x => new { x.FamilyId, x.UserId });
        builder.Property(x => x.FamilyId).ValueGeneratedNever();
        builder.Property(x => x.UserId).ValueGeneratedNever();
        builder.Property(x => x.Role).HasConversion<string>().HasMaxLength(20).IsRequired();

        // A user may belong to more than one family.
        builder.HasIndex(x => x.UserId);
    }
}
