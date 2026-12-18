using System.Security.Cryptography;
using System.Text;
using FamilyHub.Domain.Families;

namespace FamilyHub.Application.Families;

public sealed record InvitationCreated(string Code, DateTimeOffset ExpiresUtc)
{
    public override string ToString() => nameof(InvitationCreated);
}

public sealed class FamilyInvitationService(IFamilyRepository families,
    IFamilyInvitationRepository invitations, TimeProvider clock)
{
    public async Task<InvitationCreated?> CreateAsync(Guid actorUserId, Guid familyId,
        string normalizedEmail, CancellationToken ct)
    {
        var family = await families.GetAsync(familyId, ct);
        if (family is null || !family.IsOwner(actorUserId))
            return null;

        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var invitation = new FamilyInvitation(familyId, actorUserId, normalizedEmail,
            Hash(code), clock.GetUtcNow());
        await invitations.AddAsync(invitation, ct);
        return new InvitationCreated(code, invitation.ExpiresUtc);
    }

    public Task<bool> AcceptAsync(Guid actorUserId, string normalizedEmail, string? code,
        CancellationToken ct)
    {
        code = code?.Trim();
        if (actorUserId == Guid.Empty || string.IsNullOrWhiteSpace(normalizedEmail) ||
            code is null || code.Length != 64 || !code.All(Uri.IsHexDigit))
            return Task.FromResult(false);

        return invitations.AcceptAsync(Hash(code.ToUpperInvariant()), actorUserId, normalizedEmail, ct);
    }

    private static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(code)));
}
