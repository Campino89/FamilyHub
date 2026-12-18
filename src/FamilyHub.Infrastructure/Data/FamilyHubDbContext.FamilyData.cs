using FamilyHub.Domain.Families;
using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Shopping;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Data;

public partial class FamilyHubDbContext
{
    private readonly FamilyDataScope? _familyDataScope;

    // API DI supplies a scoped object even before authorization succeeds.
    // The explicit offline/design-time constructor has no scope.
    private bool RestrictFamilyData => _familyDataScope is not null;
    private Guid? ScopedFamilyId => _familyDataScope?.FamilyId;

    private void ApplyFamilyDataFilters(ModelBuilder model)
    {
        model.Entity<Meal>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue && x.FamilyId == ScopedFamilyId));
        model.Entity<MealComponent>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue && x.FamilyId == ScopedFamilyId));
        model.Entity<SideDish>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue && x.FamilyId == ScopedFamilyId));
        model.Entity<WeeklyMealPlan>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue && x.FamilyId == ScopedFamilyId));
        model.Entity<ShoppingList>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue && x.FamilyId == ScopedFamilyId));

        // Dependent rows are scoped by their parent. Also reject inconsistent
        // meal references defensively, even if an old database contained one.
        model.Entity<MealPlanEntry>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue &&
                WeeklyMealPlans.Any(p => p.Id == x.WeeklyMealPlanId && p.FamilyId == ScopedFamilyId) &&
                Meals.Any(m => m.Id == x.MealId && m.FamilyId == ScopedFamilyId)));
        model.Entity<ShoppingListItem>().HasQueryFilter(x =>
            !RestrictFamilyData || (ScopedFamilyId.HasValue &&
                ShoppingLists.Any(p => p.Id == EF.Property<Guid>(x, "ShoppingListId") &&
                    p.FamilyId == ScopedFamilyId)));
    }

    private void ApplyFamilyOwnershipToWrites()
    {
        if (!RestrictFamilyData)
            return;

        foreach (var entry in ChangeTracker.Entries<IFamilyOwned>())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted))
                continue;

            var familyId = ScopedFamilyId ??
                throw new InvalidOperationException("No verified family for a data change.");

            if (entry.State == EntityState.Added)
            {
                entry.Entity.AssignFamily(familyId);
            }
            else
            {
                var original = entry.Property<Guid?>(nameof(IFamilyOwned.FamilyId)).OriginalValue;
                if (original != familyId || entry.Entity.FamilyId != familyId)
                    throw new InvalidOperationException("Cannot modify data outside the verified family.");
            }
        }
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyFamilyOwnershipToWrites();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyFamilyOwnershipToWrites();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }
}
