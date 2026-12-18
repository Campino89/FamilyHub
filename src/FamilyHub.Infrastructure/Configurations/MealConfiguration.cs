using FamilyHub.Domain.Families;
using FamilyHub.Domain.Meals;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FamilyHub.Infrastructure.Configurations;

public class MealConfiguration : IEntityTypeConfiguration<Meal>
{
    public void Configure(EntityTypeBuilder<Meal> builder)
    {
        builder.ToTable("Meals");

        builder.HasKey(x => x.Id);

        builder.HasOne<Family>()
            .WithMany()
            .HasForeignKey(x => x.FamilyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Name)
            .IsRequired()
            .HasMaxLength(200);
        builder
            .HasMany(x => x.Components)
            .WithMany(x => x.Meals)
            .UsingEntity(j => j.ToTable("MealMealComponents"));

        builder.HasIndex(x => new { x.FamilyId, x.Name })
            .IsUnique();
    }
}
