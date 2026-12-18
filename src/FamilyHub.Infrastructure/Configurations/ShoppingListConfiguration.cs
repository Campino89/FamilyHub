using FamilyHub.Domain.Families;
using FamilyHub.Domain.Shopping;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace FamilyHub.Infrastructure.Configurations;

public class ShoppingListConfiguration
    : IEntityTypeConfiguration<ShoppingList>
{
    public void Configure(
        EntityTypeBuilder<ShoppingList> builder)
    {
        builder.ToTable("ShoppingLists");

        builder.HasKey(x => x.Id);

        builder.HasOne<Family>()
            .WithMany()
            .HasForeignKey(x => x.FamilyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Property(x => x.Year)
            .IsRequired();

        builder.Property(x => x.CalendarWeek)
            .IsRequired();

        // Pro Jahr und Kalenderwoche darf es
        // nur eine Einkaufsliste geben.
        builder.HasIndex(x => new
        {
            x.Year,
            x.CalendarWeek
        })
        .IsUnique();

        // Eine Einkaufsliste besitzt mehrere Einträge.
        // Jeder Eintrag muss zu einer Einkaufsliste gehören.
        builder.HasMany(x => x.Items)
            .WithOne()
            .HasForeignKey("ShoppingListId")
            .IsRequired()
            .OnDelete(DeleteBehavior.Cascade);
    }
}
