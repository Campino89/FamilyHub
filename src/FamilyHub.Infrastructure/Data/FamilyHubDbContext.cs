using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Families;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using FamilyHub.Infrastructure.Identity;
using FamilyHub.Domain.Shopping;

namespace FamilyHub.Infrastructure.Data;

public partial class FamilyHubDbContext : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>
{
    // Wird von EF Core Design-Time verwendet
    public FamilyHubDbContext()
    {
    }

    // Wird später von unserer API verwendet
    public FamilyHubDbContext(
        DbContextOptions<FamilyHubDbContext> options, FamilyDataScope? familyDataScope = null)
        : base(options)
    {
        _familyDataScope = familyDataScope;
    }

    public DbSet<Meal> Meals => Set<Meal>();

    public DbSet<MealPlanEntry> MealPlanEntries => Set<MealPlanEntry>();

    public DbSet<WeeklyMealPlan> WeeklyMealPlans => Set<WeeklyMealPlan>();

    public DbSet<MealComponent> MealComponents => Set<MealComponent>();

    public DbSet<SideDish> SideDishes => Set<SideDish>();

    public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();

    public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();
    public DbSet<Family> Families => Set<Family>();
    public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();
    public DbSet<FamilyInvitation> FamilyInvitations => Set<FamilyInvitation>();

    protected override void OnConfiguring(
        DbContextOptionsBuilder optionsBuilder)
    {
        if (!optionsBuilder.IsConfigured)
        {
            optionsBuilder.UseNpgsql(
                "Host=localhost;Port=5432;Database=familyhub;Username=familyhub;Password=familyhub");
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<ApplicationUser>()
            .HasIndex(x => x.NormalizedEmail)
            .IsUnique();

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(FamilyHubDbContext).Assembly);
        ApplyFamilyDataFilters(modelBuilder);
    }
}
