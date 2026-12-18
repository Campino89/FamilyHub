using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Families;
using Microsoft.EntityFrameworkCore;
using FamilyHub.Domain.Shopping;

namespace FamilyHub.Infrastructure.Data;

public class FamilyHubDbContext : DbContext
{
    // Wird von EF Core Design-Time verwendet
    public FamilyHubDbContext()
    {
    }

    // Wird später von unserer API verwendet
    public FamilyHubDbContext(
        DbContextOptions<FamilyHubDbContext> options)
        : base(options)
    {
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

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(FamilyHubDbContext).Assembly);
    }
}
