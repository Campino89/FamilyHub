using System.Data;
using FamilyHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Families;

public sealed record LegacyFamilyDataCounts(int Meals, int MealComponents, int SideDishes,
    int WeeklyMealPlans, int ShoppingLists);

/// <summary>
/// Offline migration helper. Not an HTTP endpoint and not registered in API DI.
/// Run with a fresh context, while writers are stopped, after the operator has
/// explicitly verified that all legacy data belongs to the selected family.
/// </summary>
public sealed class LegacyFamilyDataBackfill(FamilyHubDbContext db)
{
    public async Task<LegacyFamilyDataCounts> InspectAsync(CancellationToken ct = default)
    {
        return new(
            await db.Meals.CountAsync(x => x.FamilyId == null, ct),
            await db.MealComponents.CountAsync(x => x.FamilyId == null, ct),
            await db.SideDishes.CountAsync(x => x.FamilyId == null, ct),
            await db.WeeklyMealPlans.CountAsync(x => x.FamilyId == null, ct),
            await db.ShoppingLists.CountAsync(x => x.FamilyId == null, ct));
    }

    public async Task<LegacyFamilyDataCounts> AssignAsync(Guid targetFamilyId, CancellationToken ct = default)
    {
        if (targetFamilyId == Guid.Empty)
            throw new ArgumentException("An explicit family ID is required.", nameof(targetFamilyId));
        if (db.ChangeTracker.Entries().Any())
            throw new InvalidOperationException("Use a fresh DbContext for the backfill.");

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (!await db.Families.AnyAsync(x => x.Id == targetFamilyId, ct))
            throw new InvalidOperationException("The selected family does not exist.");

        // This is an all-legacy-data operation, not a way to move records
        // between families. Any existing foreign assignment aborts everything.
        if (await db.Meals.AnyAsync(x => x.FamilyId != null && x.FamilyId != targetFamilyId, ct) ||
            await db.MealComponents.AnyAsync(x => x.FamilyId != null && x.FamilyId != targetFamilyId, ct) ||
            await db.SideDishes.AnyAsync(x => x.FamilyId != null && x.FamilyId != targetFamilyId, ct) ||
            await db.WeeklyMealPlans.AnyAsync(x => x.FamilyId != null && x.FamilyId != targetFamilyId, ct) ||
            await db.ShoppingLists.AnyAsync(x => x.FamilyId != null && x.FamilyId != targetFamilyId, ct))
            throw new InvalidOperationException("Data is already assigned to another family. No changes were made.");

        var meals = await db.Meals.Where(x => x.FamilyId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FamilyId, (Guid?)targetFamilyId), ct);
        var components = await db.MealComponents.Where(x => x.FamilyId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FamilyId, (Guid?)targetFamilyId), ct);
        var sides = await db.SideDishes.Where(x => x.FamilyId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FamilyId, (Guid?)targetFamilyId), ct);
        var plans = await db.WeeklyMealPlans.Where(x => x.FamilyId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FamilyId, (Guid?)targetFamilyId), ct);
        var lists = await db.ShoppingLists.Where(x => x.FamilyId == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FamilyId, (Guid?)targetFamilyId), ct);
        await tx.CommitAsync(ct);
        return new(meals, components, sides, plans, lists);
    }
}
