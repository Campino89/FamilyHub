using FamilyHub.Domain.Families;

namespace FamilyHub.Application.Families;

public sealed record FamilySummary(Guid Id, string Name, string Role);

public sealed class FamilyService(IFamilyRepository repository)
{
    public async Task<FamilySummary> CreateAsync(Guid actorUserId, string name,
        CancellationToken cancellationToken = default)
    {
        ValidateActor(actorUserId);
        var family = new Family(name, actorUserId);
        await repository.SaveAsync(family, cancellationToken);
        return ToSummary(family, actorUserId);
    }

    public async Task<IReadOnlyList<FamilySummary>> ListAsync(Guid actorUserId,
        CancellationToken cancellationToken = default)
    {
        ValidateActor(actorUserId);
        var families = await repository.GetForUserAsync(actorUserId, cancellationToken);
        return families.Where(f => f.ContainsMember(actorUserId))
            .Select(f => ToSummary(f, actorUserId)).ToArray();
    }

    public async Task<FamilySummary?> GetAsync(Guid actorUserId, Guid familyId,
        CancellationToken cancellationToken = default)
    {
        ValidateActor(actorUserId);
        var family = await repository.GetAsync(familyId, cancellationToken);
        return family is not null && family.ContainsMember(actorUserId)
            ? ToSummary(family, actorUserId) : null;
    }

    private static FamilySummary ToSummary(Family family, Guid userId) =>
        new(family.Id, family.Name, family.Members.Single(x => x.UserId == userId).Role.ToString());

    private static void ValidateActor(Guid userId)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Authenticated user ID is required.", nameof(userId));
    }
}
