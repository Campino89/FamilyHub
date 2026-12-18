using FamilyHub.Domain.Families;
using FamilyHub.Domain.Meals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FamilyHub.Infrastructure.Persistence.Configurations;

public class MealComponentConfiguration
    : IEntityTypeConfiguration<MealComponent>
{
    public void Configure(EntityTypeBuilder<MealComponent> builder)
    {
        builder.ToTable("MealComponents");

        builder.HasKey(x => x.Id);

        builder.HasOne<Family>()
            .WithMany()
            .HasForeignKey(x => x.FamilyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);

        builder.HasIndex(x => new { x.FamilyId, x.Name })
            .IsUnique();
    }
}
