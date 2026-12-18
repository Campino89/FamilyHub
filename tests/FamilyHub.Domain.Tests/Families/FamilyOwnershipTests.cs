using FamilyHub.Domain.Families;
using FamilyHub.Domain.Meals;
using FamilyHub.Domain.Shopping;

namespace FamilyHub.Domain.Tests.Families;

public sealed class FamilyOwnershipTests
{
    private static IFamilyOwned[] CreateLegacyRoots() =>
    [
        new Meal("Test"),
        new MealComponent("Test"),
        new SideDish("Test"),
        new WeeklyMealPlan(2026, 40),
        new ShoppingList(2026, 40)
    ];

    [Fact]
    public void LegacyConstructors_RemainUnassigned()
    {
        Assert.All(CreateLegacyRoots(), root => Assert.Null(root.FamilyId));
    }

    [Fact]
    public void FamilyAssignment_IsIdempotentButCannotBeChanged()
    {
        var familyId = Guid.NewGuid();
        foreach (var root in CreateLegacyRoots())
        {
            root.AssignFamily(familyId);
            root.AssignFamily(familyId);
            Assert.Equal(familyId, root.FamilyId);
            Assert.Throws<InvalidOperationException>(() => root.AssignFamily(Guid.NewGuid()));
            Assert.Equal(familyId, root.FamilyId);
        }
    }

    [Fact]
    public void EmptyFamilyId_IsRejected()
    {
        foreach (var root in CreateLegacyRoots())
        {
            Assert.Throws<ArgumentException>(() => root.AssignFamily(Guid.Empty));
            Assert.Null(root.FamilyId);
        }
    }
}
