namespace FamilyHub.Infrastructure.Data;

/// <summary>One verified family for one API request. No selection means no family data.</summary>
public sealed class FamilyDataScope
{
    public Guid? FamilyId { get; private set; }

    public void Establish(Guid familyId)
    {
        if (familyId == Guid.Empty || (FamilyId.HasValue && FamilyId.Value != familyId))
            throw new InvalidOperationException("Invalid or changing family scope.");
        FamilyId = familyId;
    }
}
