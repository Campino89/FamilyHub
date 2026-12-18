using FamilyHub.Domain.Meals;

namespace FamilyHub.Domain.Shopping;

public class ShoppingListGenerator
{
    public ShoppingList Generate(
        WeeklyMealPlan mealPlan)
    {
        ArgumentNullException.ThrowIfNull(mealPlan);

        var shoppingList =
            new ShoppingList(
                mealPlan.Year,
                mealPlan.CalendarWeek);

        Synchronize(
            shoppingList,
            mealPlan);

        return shoppingList;
    }


    public void Synchronize(
        ShoppingList shoppingList,
        WeeklyMealPlan mealPlan)
    {
        ArgumentNullException.ThrowIfNull(
            shoppingList);

        ArgumentNullException.ThrowIfNull(
            mealPlan);

        var requiredItems =
            GetRequiredItems(
                mealPlan);

        shoppingList.SynchronizeGeneratedItems(
            requiredItems);
    }


    private static IEnumerable<string> GetRequiredItems(
        WeeklyMealPlan mealPlan)
    {
        foreach (var entry in mealPlan.Entries)
        {
            foreach (var component in entry.Meal.Components)
            {
                yield return component.Name;
            }

            foreach (var sideDish in entry.SideDishes)
            {
                yield return sideDish.Name;
            }
        }
    }
}