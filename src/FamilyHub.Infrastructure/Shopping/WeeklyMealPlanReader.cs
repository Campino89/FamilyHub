using FamilyHub.Application.Shopping;
using FamilyHub.Domain.Meals;
using FamilyHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyHub.Infrastructure.Shopping;

public sealed class WeeklyMealPlanReader(FamilyHubDbContext dbContext) : IWeeklyMealPlanReader
{
    public Task<WeeklyMealPlan?> GetAsync(int year, int calendarWeek,
        CancellationToken cancellationToken = default) =>
        dbContext.WeeklyMealPlans
            .AsNoTrackingWithIdentityResolution()
            .Include(x => x.Entries)
                .ThenInclude(x => x.Meal)
                    .ThenInclude(x => x.Components)
            .Include(x => x.Entries)
                .ThenInclude(x => x.SideDishes)
            .AsSplitQuery()
            .SingleOrDefaultAsync(x => x.Year == year && x.CalendarWeek == calendarWeek,
                cancellationToken);
}
