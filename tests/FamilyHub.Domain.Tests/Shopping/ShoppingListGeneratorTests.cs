using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Shopping;

namespace FamilyHub.Domain.Tests.Shopping;

public class ShoppingListGeneratorTests
{
    [Fact]
    public void Generate_WithMealComponent_AddsComponentToShoppingList()
    {
        var mealPlan =
            new WeeklyMealPlan(2026, 40);

        var meal =
            new Meal("Pizza");

        var component =
            new MealComponent("Thunfisch");

        meal.AddComponent(component);

        var date =
            new DateOnly(2026, 9, 28);

        mealPlan.AddMeal(date, meal);

        var generator =
            new ShoppingListGenerator();

        var shoppingList =
            generator.Generate(mealPlan);

        Assert.Contains(
            shoppingList.Items,
            x => x.Name == "Thunfisch");
    }


    [Fact]
    public void Generate_WithSideDish_AddsSideDishToShoppingList()
    {
        var mealPlan =
            new WeeklyMealPlan(2026, 40);

        var meal =
            new Meal("Frikadellen");

        var date =
            new DateOnly(2026, 9, 28);

        mealPlan.AddMeal(date, meal);

        var entry =
            mealPlan.Entries.Single(
                x => x.Date == date);

        entry.AddSideDish(
            new SideDish("Reis"));

        var generator =
            new ShoppingListGenerator();

        var shoppingList =
            generator.Generate(mealPlan);

        Assert.Contains(
            shoppingList.Items,
            x => x.Name == "Reis");
    }


    [Fact]
    public void Generate_WithComponentAndSideDish_AddsBoth()
    {
        var mealPlan =
            new WeeklyMealPlan(2026, 40);

        var meal =
            new Meal("Frikadellen");

        meal.AddComponent(
            new MealComponent("Zwiebeln"));

        var date =
            new DateOnly(2026, 9, 28);

        mealPlan.AddMeal(date, meal);

        var entry =
            mealPlan.Entries.Single(
                x => x.Date == date);

        entry.AddSideDish(
            new SideDish("Kartoffeln"));

        var generator =
            new ShoppingListGenerator();

        var shoppingList =
            generator.Generate(mealPlan);

        Assert.Contains(
            shoppingList.Items,
            x => x.Name == "Zwiebeln");

        Assert.Contains(
            shoppingList.Items,
            x => x.Name == "Kartoffeln");
    }


    [Fact]
    public void Generate_SameItemFromMultipleMeals_AddsItemOnlyOnce()
    {
        var mealPlan =
            new WeeklyMealPlan(2026, 40);

        var firstMeal =
            new Meal("Frikadellen");

        var secondMeal =
            new Meal("Hähnchen");

        mealPlan.AddMeal(
            new DateOnly(2026, 9, 28),
            firstMeal);

        mealPlan.AddMeal(
            new DateOnly(2026, 9, 29),
            secondMeal);

        var firstEntry =
            mealPlan.Entries.Single(
                x => x.Date ==
                     new DateOnly(2026, 9, 28));

        var secondEntry =
            mealPlan.Entries.Single(
                x => x.Date ==
                     new DateOnly(2026, 9, 29));

        firstEntry.AddSideDish(
            new SideDish("Reis"));

        secondEntry.AddSideDish(
            new SideDish("Reis"));

        var generator =
            new ShoppingListGenerator();

        var shoppingList =
            generator.Generate(mealPlan);

        Assert.Single(shoppingList.Items, x => x.Name == "Reis");
    }


    [Fact]
    public void Generate_UsesYearAndCalendarWeekFromMealPlan()
    {
        var mealPlan =
            new WeeklyMealPlan(2026, 40);

        var generator =
            new ShoppingListGenerator();

        var shoppingList =
            generator.Generate(mealPlan);

        Assert.Equal(
            2026,
            shoppingList.Year);

        Assert.Equal(
            40,
            shoppingList.CalendarWeek);
    }


    [Fact]
    public void Generate_WithNullMealPlan_ThrowsArgumentNullException()
    {
        var generator =
            new ShoppingListGenerator();

        Assert.Throws<ArgumentNullException>(
            () => generator.Generate(null!));
    }

    [Fact]
    public void Synchronize_KeepsManualItems()
    {
        var mealPlan =
            new WeeklyMealPlan(2026, 40);

        var shoppingList =
            new ShoppingList(2026, 40);

        shoppingList.AddItem("Milch");

        var generator =
            new ShoppingListGenerator();

        generator.Synchronize(
            shoppingList,
            mealPlan);

        var item =
            Assert.Single(
                shoppingList.Items);

        Assert.Equal(
            "Milch",
            item.Name);

        Assert.Equal(
            ShoppingListItemSource.Manual,
            item.Source);
    }
}