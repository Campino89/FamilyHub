namespace FamilyHub.Domain.Families;

public sealed class FamilyMember
{
    private FamilyMember() { }

    internal FamilyMember(Guid familyId, Guid userId, FamilyMemberRole role)
    {
        if (familyId == Guid.Empty)
            throw new ArgumentException("FamilyId must not be empty.", nameof(familyId));
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId must not be empty.", nameof(userId));

        FamilyId = familyId;
        UserId = userId;
        Role = role;
    }

    public Guid FamilyId { get; private set; }
    public Guid UserId { get; private set; }
    public FamilyMemberRole Role { get; private set; }

    internal void ChangeRole(FamilyMemberRole role) => Role = role;
}
