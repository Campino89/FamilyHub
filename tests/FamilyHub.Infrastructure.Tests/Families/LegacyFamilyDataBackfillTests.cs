using FamilyHub.Domain.Families;
using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Shopping;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Families;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Tests.Families;

public sealed class LegacyFamilyDataBackfillTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:;Foreign Keys=True");
    private readonly DbContextOptions<FamilyHubDbContext> _options;

    public LegacyFamilyDataBackfillTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<FamilyHubDbContext>().UseSqlite(_connection).Options;
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    private FamilyHubDbContext CreateContext() => new(_options);

    private async Task<Guid> CreateFamilyAsync(string name)
    {
        await using var db = CreateContext();
        var family = new Family(name, Guid.NewGuid());
        db.Families.Add(family);
        await db.SaveChangesAsync();
        return family.Id;
    }

    [Fact]
    public async Task Assign_PreservesIdsAndRelationshipsAcrossAllFiveRoots()
    {
        var familyId = await CreateFamilyAsync("Target");
        Guid mealId, componentId, sideId, planId, entryId, listId, itemId;
        await using (var db = CreateContext())
        {
            var meal = new Meal("Pasta");
            var component = new MealComponent("Nudeln");
            meal.AddComponent(component);
            var side = new SideDish("Salat");
            var plan = new WeeklyMealPlan(2026, 40);
            plan.AddMeal(new DateOnly(2026, 9, 28), meal);
            var entry = Assert.Single(plan.Entries);
            entry.AddSideDish(side);
            var list = new ShoppingList(2026, 40);
            list.AddItem("Milch");
            db.AddRange(meal, component, side, plan, list);
            await db.SaveChangesAsync();

            mealId = meal.Id;
            componentId = component.Id;
            sideId = side.Id;
            planId = plan.Id;
            entryId = entry.Id;
            listId = list.Id;
            itemId = Assert.Single(list.Items).Id;
        }

        await using (var db = CreateContext())
        {
            var helper = new LegacyFamilyDataBackfill(db);
            Assert.Equal(new LegacyFamilyDataCounts(1, 1, 1, 1, 1), await helper.InspectAsync());
            Assert.Equal(new LegacyFamilyDataCounts(1, 1, 1, 1, 1), await helper.AssignAsync(familyId));
            Assert.Equal(new LegacyFamilyDataCounts(0, 0, 0, 0, 0), await helper.InspectAsync());
            Assert.Equal(new LegacyFamilyDataCounts(0, 0, 0, 0, 0), await helper.AssignAsync(familyId));
        }

        await using (var db = CreateContext())
        {
            var meal = await db.Meals.Include(x => x.Components).SingleAsync();
            Assert.Equal(mealId, meal.Id);
            Assert.Equal(familyId, meal.FamilyId);
            Assert.Equal(componentId, Assert.Single(meal.Components).Id);
            Assert.Equal(familyId, Assert.Single(meal.Components).FamilyId);

            var plan = await db.WeeklyMealPlans.Include(x => x.Entries)
                .ThenInclude(x => x.SideDishes).SingleAsync();
            Assert.Equal(planId, plan.Id);
            Assert.Equal(familyId, plan.FamilyId);
            var entry = Assert.Single(plan.Entries);
            Assert.Equal(entryId, entry.Id);
            Assert.Equal(mealId, entry.MealId);
            Assert.Equal(sideId, Assert.Single(entry.SideDishes).Id);
            Assert.Equal(familyId, Assert.Single(entry.SideDishes).FamilyId);

            var list = await db.ShoppingLists.Include(x => x.Items).SingleAsync();
            Assert.Equal(listId, list.Id);
            Assert.Equal(familyId, list.FamilyId);
            Assert.Equal(itemId, Assert.Single(list.Items).Id);
        }
    }

    [Fact]
    public async Task UnknownFamily_LeavesLegacyDataUntouched()
    {
        await using (var db = CreateContext())
        {
            db.Meals.Add(new Meal("Legacy"));
            await db.SaveChangesAsync();
        }

        await using (var db = CreateContext())
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new LegacyFamilyDataBackfill(db).AssignAsync(Guid.NewGuid()));

        await using (var db = CreateContext())
            Assert.Null((await db.Meals.SingleAsync()).FamilyId);
    }

    [Fact]
    public async Task ForeignAssignment_AbortsWithoutClaimingOtherData()
    {
        var first = await CreateFamilyAsync("First");
        var second = await CreateFamilyAsync("Second");
        await using (var db = CreateContext())
        {
            var meal = new Meal("Owned");
            meal.AssignFamily(first);
            db.Meals.Add(meal);
            db.ShoppingLists.Add(new ShoppingList(2026, 40));
            await db.SaveChangesAsync();
        }

        await using (var db = CreateContext())
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new LegacyFamilyDataBackfill(db).AssignAsync(second));

        await using (var db = CreateContext())
        {
            Assert.Equal(first, (await db.Meals.SingleAsync()).FamilyId);
            Assert.Null((await db.ShoppingLists.SingleAsync()).FamilyId);
        }
    }

    [Fact]
    public async Task MissingFamilyForeignKey_IsRejectedByDatabase()
    {
        await using var db = CreateContext();
        var meal = new Meal("Invalid");
        meal.AssignFamily(Guid.NewGuid());
        db.Meals.Add(meal);
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task FailureInLastTable_RollsBackEarlierAssignments()
    {
        var familyId = await CreateFamilyAsync("Target");
        await using (var db = CreateContext())
        {
            db.Meals.Add(new Meal("Legacy"));
            db.ShoppingLists.Add(new ShoppingList(2026, 40));
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER FailLegacyOwnership BEFORE UPDATE OF FamilyId ON ShoppingLists " +
                "BEGIN SELECT RAISE(ABORT, 'test rollback'); END;");
        }

        await using (var db = CreateContext())
            await Assert.ThrowsAsync<SqliteException>(() =>
                new LegacyFamilyDataBackfill(db).AssignAsync(familyId));

        await using (var db = CreateContext())
        {
            Assert.Null((await db.Meals.SingleAsync()).FamilyId);
            Assert.Null((await db.ShoppingLists.SingleAsync()).FamilyId);
        }
    }

    public void Dispose() => _connection.Dispose();
}
