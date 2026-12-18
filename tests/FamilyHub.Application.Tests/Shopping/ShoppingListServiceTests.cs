using FamilyHub.Application.Shopping;
using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Shopping;

namespace FamilyHub.Application.Tests.Shopping;

public sealed class ShoppingListServiceTests
{
    private readonly FakeShoppingLists _lists = new();
    private readonly FakeMealPlans _plans = new();
    private readonly ShoppingListService _service;

    public ShoppingListServiceTests() => _service = new(_lists, _plans);

    [Fact]
    public async Task Get_MissingList_DoesNotSave()
    {
        Assert.Null(await _service.GetAsync(2026, 40));
        Assert.Equal(0, _lists.SaveCount);
    }

    [Fact]
    public async Task AddItem_WithoutMealPlan_CreatesManualList()
    {
        var list = await _service.AddItemAsync(2026, 40, " Milch ");
        var item = Assert.Single(list.Items);
        Assert.Equal("Milch", item.Name);
        Assert.Equal(ShoppingListItemSource.Manual, item.Source);
        Assert.Same(list, await _service.GetAsync(2026, 40));
        Assert.Equal(1, _lists.SaveCount);
    }

    [Fact]
    public async Task AddItem_DuplicateName_DoesNotCreateDuplicate()
    {
        var list = await _service.AddItemAsync(2026, 40, "Milch");
        var again = await _service.AddItemAsync(2026, 40, " MILCH ");
        Assert.Equal(list.Id, again.Id);
        Assert.Single(again.Items);
    }

    [Fact]
    public async Task Generate_MissingMealPlan_DoesNotOverwriteManualList()
    {
        var list = await _service.AddItemAsync(2026, 40, "Brot");
        Assert.Null(await _service.GenerateAsync(2026, 40));
        Assert.Same(list, await _service.GetAsync(2026, 40));
        Assert.Single(list.Items);
        Assert.Equal(1, _lists.SaveCount);
    }

    [Fact]
    public async Task Generate_UsesMealComponentsAndSideDishes()
    {
        _plans.Plan = MakePlan();
        var list = Assert.IsType<ShoppingList>(await _service.GenerateAsync(2026, 40));
        Assert.Equal(2, list.Items.Count);
        Assert.Contains(list.Items, x => x.Name == "Reis");
        Assert.Contains(list.Items, x => x.Name == "Kartoffeln");
        Assert.All(list.Items, x => Assert.Equal(ShoppingListItemSource.MealPlan, x.Source));
        Assert.Equal(1, _lists.SaveCount);
    }

    [Fact]
    public async Task Generate_Again_PreservesManualAndCompletedAndRemovesObsoleteItems()
    {
        var plan = MakePlan();
        _plans.Plan = plan;
        var list = Assert.IsType<ShoppingList>(await _service.GenerateAsync(2026, 40));
        var rice = list.Items.Single(x => x.Name == "Reis");
        await _service.SetCompletedAsync(2026, 40, rice.Id, true);
        await _service.AddItemAsync(2026, 40, "Milch");

        var entry = plan.Entries.Single();
        entry.RemoveSideDish(entry.SideDishes.Single());
        entry.AddSideDish(new SideDish("Brokkoli"));

        var next = Assert.IsType<ShoppingList>(await _service.GenerateAsync(2026, 40));
        var again = Assert.IsType<ShoppingList>(await _service.GenerateAsync(2026, 40));
        Assert.Equal(list.Id, next.Id);
        Assert.Equal(3, again.Items.Count);
        Assert.DoesNotContain(again.Items, x => x.Name == "Kartoffeln");
        Assert.Contains(again.Items, x => x.Name == "Brokkoli");
        Assert.Contains(again.Items, x => x.Name == "Milch" &&
            x.Source == ShoppingListItemSource.Manual);
        Assert.True(again.Items.Single(x => x.Id == rice.Id).IsCompleted);
    }

    [Fact]
    public async Task SetCompleted_CanCompleteAndReopen()
    {
        var list = await _service.AddItemAsync(2026, 40, "Brot");
        var item = Assert.Single(list.Items);
        Assert.NotNull(await _service.SetCompletedAsync(2026, 40, item.Id, true));
        Assert.True(item.IsCompleted);
        Assert.NotNull(await _service.SetCompletedAsync(2026, 40, item.Id, false));
        Assert.False(item.IsCompleted);
        Assert.Equal(3, _lists.SaveCount);
    }

    [Fact]
    public async Task DeleteItem_RemovesItemAndSaves()
    {
        var list = await _service.AddItemAsync(2026, 40, "Brot");
        var item = Assert.Single(list.Items);
        Assert.True(await _service.DeleteItemAsync(2026, 40, item.Id));
        Assert.Empty(list.Items);
        Assert.Equal(2, _lists.SaveCount);
    }

    [Fact]
    public async Task UpdateOrDelete_ItemFromOtherWeek_DoesNotSave()
    {
        var first = await _service.AddItemAsync(2026, 40, "Brot");
        await _service.AddItemAsync(2026, 41, "Milch");
        var id = Assert.Single(first.Items).Id;
        Assert.Null(await _service.SetCompletedAsync(2026, 41, id, true));
        Assert.False(await _service.DeleteItemAsync(2026, 41, id));
        Assert.False(Assert.Single(first.Items).IsCompleted);
        Assert.Equal(2, _lists.SaveCount);
    }

    [Theory]
    [InlineData(2025, 53)]
    [InlineData(2026, 0)]
    [InlineData(2026, 54)]
    [InlineData(0, 1)]
    public async Task InvalidWeek_RejectsAllOperations(int year, int calendarWeek)
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GetAsync(year, calendarWeek));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.GenerateAsync(year, calendarWeek));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.AddItemAsync(year, calendarWeek, "Milch"));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.SetCompletedAsync(year, calendarWeek, Guid.NewGuid(), true));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => _service.DeleteItemAsync(year, calendarWeek, Guid.NewGuid()));
        Assert.Equal(0, _lists.SaveCount);
    }

    [Fact]
    public async Task AddItem_InvalidName_DoesNotSave()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AddItemAsync(2026, 40, "  "));
        await Assert.ThrowsAsync<ArgumentException>(() => _service.AddItemAsync(2026, 40, new string('a', 201)));
        Assert.Equal(0, _lists.SaveCount);
    }

    private static WeeklyMealPlan MakePlan()
    {
        var plan = new WeeklyMealPlan(2026, 40);
        var meal = new Meal("Hähnchen");
        meal.AddComponent(new MealComponent("Reis"));
        plan.AddMeal(new DateOnly(2026, 9, 28), meal);
        plan.Entries.Single().AddSideDish(new SideDish("Kartoffeln"));
        return plan;
    }

    private sealed class FakeShoppingLists : IShoppingListRepository
    {
        private readonly Dictionary<(int Year, int Week), ShoppingList> _storage = new();
        public int SaveCount { get; private set; }

        public Task<ShoppingList?> GetAsync(int year, int calendarWeek,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _storage.TryGetValue((year, calendarWeek), out var list);
            return Task.FromResult(list);
        }

        public Task SaveAsync(ShoppingList list, CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _storage[(list.Year, list.CalendarWeek)] = list;
            SaveCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeMealPlans : IWeeklyMealPlanReader
    {
        public WeeklyMealPlan? Plan { get; set; }
        public Task<WeeklyMealPlan?> GetAsync(int year, int calendarWeek,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(Plan is not null && Plan.Year == year && Plan.CalendarWeek == calendarWeek
                ? Plan : null);
        }
    }
}
