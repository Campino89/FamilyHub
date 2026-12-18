using FamilyHub.Application.Shopping;
using FamilyHub.Domain.Shopping;
using FamilyHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Shopping;

/// <summary>
/// Scoped repository. Load and save an existing aggregate within the same
/// repository and DbContext scope. New aggregates can be saved directly.
/// </summary>
public sealed class ShoppingListRepository(FamilyHubDbContext dbContext) : IShoppingListRepository
{
    private readonly Dictionary<Guid, LoadedList> _loaded = new();

    public async Task<ShoppingList?> GetAsync(int year, int calendarWeek,
        CancellationToken cancellationToken = default)
    {
        var list = await dbContext.ShoppingLists
            .AsTracking()
            .Include(x => x.Items)
            .SingleOrDefaultAsync(x => x.Year == year && x.CalendarWeek == calendarWeek,
                cancellationToken);

        if (list is not null)
            _loaded.TryAdd(list.Id, Snapshot(list));

        return list;
    }

    public async Task SaveAsync(ShoppingList list, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(list);

        if (!_loaded.TryGetValue(list.Id, out var previous))
        {
            // Prevent accidentally treating a detached existing list as a new list.
            var exists = await dbContext.ShoppingLists.AnyAsync(
                x => x.Id == list.Id ||
                     (x.Year == list.Year && x.CalendarWeek == list.CalendarWeek),
                cancellationToken);

            if (exists)
                throw new InvalidOperationException(
                    "An existing shopping list must be loaded in the current repository scope.");

            dbContext.ShoppingLists.Add(list);
        }
        else
        {
            if (!ReferenceEquals(previous.Aggregate, list))
                throw new InvalidOperationException("The shopping list instance is not tracked by this repository.");

            var current = list.Items.ToDictionary(x => x.Id);

            // Explicit relationship changes avoid interpreting preassigned GUIDs
            // on newly added domain entities as updates to existing rows.
            foreach (var removed in previous.Items.Values.Where(x => !current.ContainsKey(x.Id)))
                dbContext.ShoppingListItems.Remove(removed);

            foreach (var added in current.Values.Where(x => !previous.Items.ContainsKey(x.Id)))
            {
                var entry = dbContext.ShoppingListItems.Add(added);
                entry.Property<Guid>("ShoppingListId").CurrentValue = list.Id;
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        _loaded[list.Id] = Snapshot(list);
    }

    private static LoadedList Snapshot(ShoppingList list) =>
        new(list, list.Items.ToDictionary(x => x.Id));

    private sealed record LoadedList(ShoppingList Aggregate,
        Dictionary<Guid, ShoppingListItem> Items);
}
