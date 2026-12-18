using FamilyHub.Domain.Families;
namespace FamilyHub.Domain.Shopping;

public class ShoppingList : IFamilyOwned
{
    private readonly List<ShoppingListItem> _items = new();

    private ShoppingList()
    {
    }

    public ShoppingList(
        int year,
        int calendarWeek)
    {
        if (calendarWeek < 1 || calendarWeek > 53)
        {
            throw new ArgumentOutOfRangeException(
                nameof(calendarWeek));
        }

        Id = Guid.NewGuid();
        Year = year;
        CalendarWeek = calendarWeek;
    }

    public Guid Id { get; private set; }

    public Guid? FamilyId { get; private set; }

    public void AssignFamily(Guid familyId) => FamilyId = FamilyOwnership.Assign(FamilyId, familyId);

    public int Year { get; private set; }

    public int CalendarWeek { get; private set; }

    public IReadOnlyCollection<ShoppingListItem> Items
        => _items;


    public void AddItem(string name)
    {
        AddItem(
            name,
            ShoppingListItemSource.Manual);
    }


    public void AddGeneratedItem(string name)
    {
        AddItem(
            name,
            ShoppingListItemSource.MealPlan);
    }


    private void AddItem(
        string name,
        ShoppingListItemSource source)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Der Name des Einkaufslisteneintrags darf nicht leer sein.",
                nameof(name));
        }

        var normalizedName = name.Trim();

        var existingItem =
            _items.FirstOrDefault(x =>
                string.Equals(
                    x.Name,
                    normalizedName,
                    StringComparison.OrdinalIgnoreCase));

        if (existingItem is not null)
        {
            return;
        }

        _items.Add(
            new ShoppingListItem(
                normalizedName,
                source));
    }


    public void RemoveItem(
        ShoppingListItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        _items.Remove(item);
    }


    public void SynchronizeGeneratedItems(
        IEnumerable<string> requiredItems)
    {
        ArgumentNullException.ThrowIfNull(requiredItems);

        var requiredNames =
            requiredItems
                .Where(x =>
                    !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(
                    StringComparer.OrdinalIgnoreCase)
                .ToHashSet(
                    StringComparer.OrdinalIgnoreCase);


        // Automatische Einträge entfernen,
        // die im aktuellen Wochenplan nicht mehr benötigt werden.
        var generatedItemsToRemove =
            _items
                .Where(x =>
                    x.Source ==
                    ShoppingListItemSource.MealPlan)
                .Where(x =>
                    !requiredNames.Contains(x.Name))
                .ToList();

        foreach (var item in generatedItemsToRemove)
        {
            _items.Remove(item);
        }


        // Fehlende Einträge aus dem aktuellen
        // Wochenplan ergänzen.
        foreach (var name in requiredNames)
        {
            var exists =
                _items.Any(x =>
                    string.Equals(
                        x.Name,
                        name,
                        StringComparison.OrdinalIgnoreCase));

            if (exists)
            {
                continue;
            }

            _items.Add(
                new ShoppingListItem(
                    name,
                    ShoppingListItemSource.MealPlan));
        }
    }
}
