namespace FamilyHub.Domain.Families;

/// <summary>
/// Aggregate root for one household. Authorization of the acting user
/// belongs to the application layer, not to this entity.
/// </summary>
public sealed class Family
{
    public const int MaxNameLength = 100;
    private readonly List<FamilyMember> _members = new();

    private Family() { }

    public Family(string name, Guid ownerUserId)
    {
        ValidateUserId(ownerUserId);
        Name = NormalizeName(name);
        Id = Guid.NewGuid();
        _members.Add(new FamilyMember(Id, ownerUserId, FamilyMemberRole.Owner));
    }

    public Guid Id { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public IReadOnlyCollection<FamilyMember> Members => _members.AsReadOnly();

    public Guid OwnerUserId =>
        _members.Single(x => x.Role == FamilyMemberRole.Owner).UserId;

    public void Rename(string name) => Name = NormalizeName(name);

    public bool ContainsMember(Guid userId) => _members.Any(x => x.UserId == userId);

    public bool IsOwner(Guid userId) =>
        _members.Any(x => x.UserId == userId && x.Role == FamilyMemberRole.Owner);

    public bool AddMember(Guid userId)
    {
        ValidateUserId(userId);
        if (ContainsMember(userId))
            return false;

        _members.Add(new FamilyMember(Id, userId, FamilyMemberRole.Member));
        return true;
    }

    public bool RemoveMember(Guid userId)
    {
        ValidateUserId(userId);
        var member = _members.SingleOrDefault(x => x.UserId == userId);
        if (member is null)
            return false;

        if (member.Role == FamilyMemberRole.Owner)
            throw new InvalidOperationException("The owner cannot be removed. Transfer ownership first.");

        return _members.Remove(member);
    }

    public void TransferOwnership(Guid newOwnerUserId)
    {
        ValidateUserId(newOwnerUserId);
        var newOwner = _members.SingleOrDefault(x => x.UserId == newOwnerUserId)
            ?? throw new InvalidOperationException("The new owner must already be a family member.");
        var currentOwner = _members.Single(x => x.Role == FamilyMemberRole.Owner);

        if (ReferenceEquals(newOwner, currentOwner))
            return;

        currentOwner.ChangeRole(FamilyMemberRole.Member);
        newOwner.ChangeRole(FamilyMemberRole.Owner);
    }

    private static string NormalizeName(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("The family name must not be empty.", nameof(name));

        var normalized = name.Trim();
        if (normalized.Length > MaxNameLength)
            throw new ArgumentException($"The family name exceeds {MaxNameLength} characters.", nameof(name));

        return normalized;
    }

    private static void ValidateUserId(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("UserId must not be empty.", nameof(userId));
    }
}
