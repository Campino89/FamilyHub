using System.Globalization;
using FamilyHub.Domain.Shopping;

namespace FamilyHub.Application.Shopping;

public sealed class ShoppingListService(
    IShoppingListRepository shoppingLists,
    IWeeklyMealPlanReader mealPlans)
{
    private readonly ShoppingListGenerator _generator = new();

    public async Task<ShoppingList?> GetAsync(int year, int calendarWeek,
        CancellationToken cancellationToken = default)
    {
        ValidateWeek(year, calendarWeek);
        return await shoppingLists.GetAsync(year, calendarWeek, cancellationToken);
    }

    // Returns null when no meal plan exists. Does not remove a manual list.
    public async Task<ShoppingList?> GenerateAsync(int year, int calendarWeek,
        CancellationToken cancellationToken = default)
    {
        ValidateWeek(year, calendarWeek);

        var plan = await mealPlans.GetAsync(year, calendarWeek, cancellationToken);
        if (plan is null)
            return null;

        var list = await shoppingLists.GetAsync(year, calendarWeek, cancellationToken);
        if (list is null)
            list = _generator.Generate(plan);
        else
            _generator.Synchronize(list, plan);

        await shoppingLists.SaveAsync(list, cancellationToken);
        return list;
    }

    // Manual items do not require a meal plan.
    public async Task<ShoppingList> AddItemAsync(int year, int calendarWeek, string name,
        CancellationToken cancellationToken = default)
    {
        ValidateWeek(year, calendarWeek);
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 200)
            throw new ArgumentException("Der Name muss zwischen 1 und 200 Zeichen lang sein.",
                nameof(name));

        var list = await shoppingLists.GetAsync(year, calendarWeek, cancellationToken)
            ?? new ShoppingList(year, calendarWeek);

        list.AddItem(name);
        await shoppingLists.SaveAsync(list, cancellationToken);
        return list;
    }

    public async Task<ShoppingList?> SetCompletedAsync(int year, int calendarWeek,
        Guid itemId, bool isCompleted, CancellationToken cancellationToken = default)
    {
        ValidateWeek(year, calendarWeek);
        var list = await shoppingLists.GetAsync(year, calendarWeek, cancellationToken);
        var item = list?.Items.SingleOrDefault(x => x.Id == itemId);
        if (list is null || item is null)
            return null;

        if (isCompleted)
            item.Complete();
        else
            item.Reopen();

        await shoppingLists.SaveAsync(list, cancellationToken);
        return list;
    }

    public async Task<bool> DeleteItemAsync(int year, int calendarWeek, Guid itemId,
        CancellationToken cancellationToken = default)
    {
        ValidateWeek(year, calendarWeek);
        var list = await shoppingLists.GetAsync(year, calendarWeek, cancellationToken);
        var item = list?.Items.SingleOrDefault(x => x.Id == itemId);
        if (list is null || item is null)
            return false;

        list.RemoveItem(item);
        await shoppingLists.SaveAsync(list, cancellationToken);
        return true;
    }

    private static void ValidateWeek(int year, int calendarWeek)
    {
        if (year is < 1 or > 9999)
            throw new ArgumentOutOfRangeException(nameof(year));

        if (calendarWeek < 1 || calendarWeek > ISOWeek.GetWeeksInYear(year))
            throw new ArgumentOutOfRangeException(nameof(calendarWeek));
    }
}
