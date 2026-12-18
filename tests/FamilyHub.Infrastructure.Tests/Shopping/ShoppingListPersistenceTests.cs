using FamilyHub.Application.Shopping;
using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Shopping;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Shopping;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Tests.Shopping;

public sealed class ShoppingListPersistenceTests : IDisposable
{
    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private readonly DbContextOptions<FamilyHubDbContext> _options;

    public ShoppingListPersistenceTests()
    {
        _connection.Open();
        _options = new DbContextOptionsBuilder<FamilyHubDbContext>()
            .UseSqlite(_connection)
            .Options;
        using var db = CreateContext();
        db.Database.EnsureCreated();
    }

    private FamilyHubDbContext CreateContext() => new(_options);

    private static ShoppingListService CreateService(FamilyHubDbContext db) =>
        new(new ShoppingListRepository(db), new WeeklyMealPlanReader(db));

    [Fact]
    public async Task Get_MissingListAndMealPlan_ReturnNull()
    {
        await using var db = CreateContext();
        Assert.Null(await new ShoppingListRepository(db).GetAsync(2026, 40));
        Assert.Null(await new WeeklyMealPlanReader(db).GetAsync(2026, 40));
    }

    [Fact]
    public async Task AddItem_WithoutMealPlan_PersistsNewListAndItem()
    {
        Guid id;
        await using (var db = CreateContext())
        {
            var list = await CreateService(db).AddItemAsync(2026, 40, "Milch");
            id = Assert.Single(list.Items).Id;
        }
        await using (var db = CreateContext())
        {
            var list = Assert.IsType<ShoppingList>(await CreateService(db).GetAsync(2026, 40));
            var item = Assert.Single(list.Items);
            Assert.Equal(id, item.Id);
            Assert.Equal("Milch", item.Name);
            Assert.Equal(ShoppingListItemSource.Manual, item.Source);
            Assert.False(item.IsCompleted);
            Assert.Equal(1, await db.ShoppingLists.CountAsync());
        }
    }

    [Fact]
    public async Task AddItem_ExistingList_InsertsNewChildAndPreventsDuplicates()
    {
        await using (var db = CreateContext())
            await CreateService(db).AddItemAsync(2026, 40, "Milch");

        await using (var db = CreateContext())
        {
            var service = CreateService(db);
            await service.AddItemAsync(2026, 40, "MILCH");
            await service.AddItemAsync(2026, 40, "Brot");
        }
        await using (var db = CreateContext())
        {
            var list = Assert.IsType<ShoppingList>(await CreateService(db).GetAsync(2026, 40));
            Assert.Equal(2, list.Items.Count);
            Assert.Equal(2, await db.ShoppingListItems.CountAsync());
            Assert.Equal(1, await db.ShoppingLists.CountAsync());
        }
    }

    [Fact]
    public async Task SetCompletedAndDelete_PersistAcrossContexts()
    {
        Guid id;
        await using (var db = CreateContext())
            id = Assert.Single((await CreateService(db).AddItemAsync(2026, 40, "Brot")).Items).Id;

        await using (var db = CreateContext())
            Assert.NotNull(await CreateService(db).SetCompletedAsync(2026, 40, id, true));

        await using (var db = CreateContext())
        {
            var service = CreateService(db);
            var list = Assert.IsType<ShoppingList>(await service.GetAsync(2026, 40));
            Assert.True(Assert.Single(list.Items).IsCompleted);
            Assert.NotNull(await service.SetCompletedAsync(2026, 40, id, false));
        }
        await using (var db = CreateContext())
        {
            var service = CreateService(db);
            var list = Assert.IsType<ShoppingList>(await service.GetAsync(2026, 40));
            Assert.False(Assert.Single(list.Items).IsCompleted);
            Assert.True(await service.DeleteItemAsync(2026, 40, id));
        }
        await using (var db = CreateContext())
        {
            Assert.Empty(await db.ShoppingListItems.ToListAsync());
            Assert.Empty(Assert.IsType<ShoppingList>(
                await CreateService(db).GetAsync(2026, 40)).Items);
        }
    }

    [Fact]
    public async Task Reader_LoadsComponentsAndSideDishesWithoutTracking()
    {
        await SeedMealPlan();
        await using var db = CreateContext();
        var plan = Assert.IsType<WeeklyMealPlan>(
            await new WeeklyMealPlanReader(db).GetAsync(2026, 40));
        var entry = Assert.Single(plan.Entries);
        Assert.Equal("Reis", Assert.Single(entry.Meal.Components).Name);
        Assert.Equal("Kartoffeln", Assert.Single(entry.SideDishes).Name);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task GenerateAndSynchronize_PersistsAdditionsRemovalsAndCompletedItems()
    {
        await SeedMealPlan();
        Guid id;
        Guid riceId;
        await using (var db = CreateContext())
        {
            var service = CreateService(db);
            var list = Assert.IsType<ShoppingList>(await service.GenerateAsync(2026, 40));
            id = list.Id;
            Assert.Equal(2, list.Items.Count);
            riceId = list.Items.Single(x => x.Name == "Reis").Id;
            await service.SetCompletedAsync(2026, 40, riceId, true);
            await service.AddItemAsync(2026, 40, "Milch");
        }
        await using (var db = CreateContext())
        {
            var plan = await db.WeeklyMealPlans
                .Include(x => x.Entries).ThenInclude(x => x.SideDishes)
                .SingleAsync();
            var entry = plan.Entries.Single();
            entry.RemoveSideDish(entry.SideDishes.Single());
            var broccoli = new SideDish("Brokkoli");
            db.SideDishes.Add(broccoli);
            entry.AddSideDish(broccoli);
            await db.SaveChangesAsync();
        }
        await using (var db = CreateContext())
        {
            var service = CreateService(db);
            Assert.NotNull(await service.GenerateAsync(2026, 40));
            Assert.NotNull(await service.GenerateAsync(2026, 40));
        }
        await using (var db = CreateContext())
        {
            var list = Assert.IsType<ShoppingList>(await CreateService(db).GetAsync(2026, 40));
            Assert.Equal(id, list.Id);
            Assert.Equal(3, list.Items.Count);
            Assert.True(list.Items.Single(x => x.Id == riceId).IsCompleted);
            Assert.Contains(list.Items, x => x.Name == "Milch" && x.Source == ShoppingListItemSource.Manual);
            Assert.Contains(list.Items, x => x.Name == "Brokkoli" && x.Source == ShoppingListItemSource.MealPlan);
            Assert.DoesNotContain(await db.ShoppingListItems.ToListAsync(), x => x.Name == "Kartoffeln");
            Assert.Equal(3, await db.ShoppingListItems.CountAsync());
        }
    }

    [Fact]
    public async Task Save_SecondListForSameWeek_RejectsWithoutInserting()
    {
        await using (var db = CreateContext())
            await new ShoppingListRepository(db).SaveAsync(new ShoppingList(2026, 40));
        await using (var db = CreateContext())
        {
            await Assert.ThrowsAsync<InvalidOperationException>(() =>
                new ShoppingListRepository(db).SaveAsync(new ShoppingList(2026, 40)));
            Assert.Equal(1, await db.ShoppingLists.CountAsync());
        }
    }

    private async Task SeedMealPlan()
    {
        await using var db = CreateContext();
        var plan = new WeeklyMealPlan(2026, 40);
        var meal = new Meal("Hähnchen");
        meal.AddComponent(new MealComponent("Reis"));
        plan.AddMeal(new DateOnly(2026, 9, 28), meal);
        plan.Entries.Single().AddSideDish(new SideDish("Kartoffeln"));
        db.WeeklyMealPlans.Add(plan);
        await db.SaveChangesAsync();
    }

    public void Dispose() => _connection.Dispose();
}
