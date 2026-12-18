using FamilyHub.Domain.Meals;

namespace FamilyHub.Application.Shopping;

public interface IWeeklyMealPlanReader
{
    /// <summary>
    /// Returns the weekly plan with meal components and side dishes loaded.
    /// </summary>
    Task<WeeklyMealPlan?> GetAsync(int year, int calendarWeek,
        CancellationToken cancellationToken = default);
}
