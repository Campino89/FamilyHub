using FamilyHub.Domain.Shopping;

namespace FamilyHub.Domain.Tests.Shopping;

public class ShoppingListTests
{
    [Fact]
    public void Constructor_WithValidWeek_CreatesShoppingList()
    {
        var shoppingList =
            new ShoppingList(2026, 40);

        Assert.NotEqual(
            Guid.Empty,
            shoppingList.Id);

        Assert.Equal(
            2026,
            shoppingList.Year);

        Assert.Equal(
            40,
            shoppingList.CalendarWeek);

        Assert.Empty(
            shoppingList.Items);
    }

    [Fact]
    public void AddItem_AddsItem()
    {
        var shoppingList =
            new ShoppingList(2026, 40);

        shoppingList.AddItem("Reis");

        var item =
            Assert.Single(
                shoppingList.Items);

        Assert.Equal(
            "Reis",
            item.Name);

        Assert.False(
            item.IsCompleted);
    }

    [Fact]
    public void AddItem_TrimsName()
    {
        var shoppingList =
            new ShoppingList(2026, 40);

        shoppingList.AddItem(
            "  Reis  ");

        var item =
            Assert.Single(
                shoppingList.Items);

        Assert.Equal(
            "Reis",
            item.Name);
    }

    [Fact]
    public void AddItem_SameItemTwice_DoesNotAddDuplicate()
    {
        var shoppingList =
            new ShoppingList(2026, 40);

        shoppingList.AddItem("Reis");
        shoppingList.AddItem("Reis");

        Assert.Single(
            shoppingList.Items);
    }

    [Fact]
    public void AddItem_SameItemWithDifferentCase_DoesNotAddDuplicate()
    {
        var shoppingList =
            new ShoppingList(2026, 40);

        shoppingList.AddItem("Reis");
        shoppingList.AddItem("REIS");

        Assert.Single(
            shoppingList.Items);
    }

    [Fact]
    public void RemoveItem_RemovesItem()
    {
        var shoppingList =
            new ShoppingList(2026, 40);

        shoppingList.AddItem("Reis");

        var item =
            Assert.Single(
                shoppingList.Items);

        shoppingList.RemoveItem(item);

        Assert.Empty(
            shoppingList.Items);
    }

    [Fact]
    public void Complete_MarksItemAsCompleted()
    {
        var item =
            new ShoppingListItem("Reis");

        item.Complete();

        Assert.True(
            item.IsCompleted);
    }

    [Fact]
    public void Reopen_MarksItemAsNotCompleted()
    {
        var item =
            new ShoppingListItem("Reis");

        item.Complete();
        item.Reopen();

        Assert.False(
            item.IsCompleted);
    }
}