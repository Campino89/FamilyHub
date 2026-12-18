using FamilyHub.Domain.Shopping;

namespace FamilyHub.Application.Shopping;

public interface IShoppingListRepository
{
    Task<ShoppingList?> GetAsync(int year, int calendarWeek,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists the entire aggregate, creating it if necessary and saving
    /// added, changed and removed items. Must not create a second list for the week.
    /// </summary>
    Task SaveAsync(ShoppingList list, CancellationToken cancellationToken = default);
}
