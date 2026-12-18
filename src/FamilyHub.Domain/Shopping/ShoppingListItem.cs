namespace FamilyHub.Domain.Shopping;

public class ShoppingListItem
{
    public Guid Id { get; private set; }

    public string Name { get; private set; } = string.Empty;

    public bool IsCompleted { get; private set; }

    public ShoppingListItemSource Source { get; private set; }

    private ShoppingListItem()
    {
    }

    public ShoppingListItem(
        string name,
        ShoppingListItemSource source = ShoppingListItemSource.Manual)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException(
                "Der Name des Einkaufslisteneintrags darf nicht leer sein.",
                nameof(name));
        }

        Id = Guid.NewGuid();
        Name = name.Trim();
        Source = source;
    }

    public void Complete()
    {
        IsCompleted = true;
    }

    public void Reopen()
    {
        IsCompleted = false;
    }
}