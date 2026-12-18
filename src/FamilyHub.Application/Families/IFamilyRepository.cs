using FamilyHub.Domain.Families;

namespace FamilyHub.Application.Families;

public interface IFamilyRepository
{
    Task<Family?> GetAsync(Guid familyId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns only families of which the supplied user is a member.
    /// The caller must supply the authenticated user's ID where applicable.
    /// </summary>
    Task<IReadOnlyList<Family>> GetForUserAsync(Guid userId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Saves a new family or a family loaded in the same repository scope.
    /// </summary>
    Task SaveAsync(Family family, CancellationToken cancellationToken = default);
}
