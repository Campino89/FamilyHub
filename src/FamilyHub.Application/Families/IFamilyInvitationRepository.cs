using FamilyHub.Domain.Families;

namespace FamilyHub.Application.Families;

public interface IFamilyInvitationRepository
{
    Task AddAsync(FamilyInvitation invitation, CancellationToken ct);

    // Atomically consumes an eligible invitation and adds the actor to its family.
    Task<bool> AcceptAsync(string tokenHash, Guid actorUserId, string normalizedEmail,
        CancellationToken ct);
}
