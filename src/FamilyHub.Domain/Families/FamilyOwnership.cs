namespace FamilyHub.Domain.Families;

/// <summary>
/// Transitional ownership: null identifies data created before family scoping.
/// New scoped application operations will require a verified family ID.
/// </summary>
public interface IFamilyOwned
{
    Guid? FamilyId { get; }
    void AssignFamily(Guid familyId);
}

public static class FamilyOwnership
{
    public static Guid Assign(Guid? current, Guid familyId)
    {
        if (familyId == Guid.Empty)
            throw new ArgumentException("FamilyId must not be empty.", nameof(familyId));
        if (current.HasValue && current.Value != familyId)
            throw new InvalidOperationException("Existing family ownership cannot be reassigned.");
        return familyId;
    }
}
