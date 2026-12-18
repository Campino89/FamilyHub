using FamilyHub.Application.Families;
using FamilyHub.Domain.Families;
using FamilyHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace FamilyHub.Infrastructure.Families;

public sealed class FamilyInvitationRepository(FamilyHubDbContext db,
    IFamilyRepository families, TimeProvider clock) : IFamilyInvitationRepository
{
    public async Task AddAsync(FamilyInvitation invitation, CancellationToken ct)
    {
        db.FamilyInvitations.Add(invitation);
        await db.SaveChangesAsync(ct);
    }

    public async Task<bool> AcceptAsync(string tokenHash, Guid actorUserId, string normalizedEmail,
        CancellationToken ct)
    {
        var invitation = await db.FamilyInvitations.AsTracking()
            .SingleOrDefaultAsync(x => x.TokenHash == tokenHash, ct);

        if (invitation is null || !invitation.CanAccept(normalizedEmail, clock.GetUtcNow()))
            return false;

        var family = await families.GetAsync(invitation.FamilyId, ct);
        if (family is null || !family.IsOwner(invitation.InvitedByUserId))
            return false;

        if (!invitation.TryAccept(normalizedEmail, clock.GetUtcNow()))
            return false;

        family.AddMember(actorUserId);

        try
        {
            // FamilyRepository uses this same scoped DbContext. Both changes
            // are committed by its single relational SaveChanges transaction.
            await families.SaveAsync(family, ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
            { SqlState: PostgresErrorCodes.UniqueViolation, ConstraintName: "PK_FamilyMembers" })
        {
            // A different request concurrently created the same membership.
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
