namespace FamilyHub.Domain.Families;

public sealed class FamilyInvitation
{
    private FamilyInvitation() { }

    public FamilyInvitation(Guid familyId, Guid invitedByUserId, string normalizedEmail,
        string tokenHash, DateTimeOffset createdUtc)
    {
        if (familyId == Guid.Empty || invitedByUserId == Guid.Empty)
            throw new ArgumentException("Family and inviter are required.");
        if (string.IsNullOrWhiteSpace(normalizedEmail) || normalizedEmail.Length > 256)
            throw new ArgumentException("Invalid email.", nameof(normalizedEmail));
        if (tokenHash is null || tokenHash.Length != 64 || !tokenHash.All(Uri.IsHexDigit))
            throw new ArgumentException("Invalid token hash.", nameof(tokenHash));

        Id = Guid.NewGuid();
        FamilyId = familyId;
        InvitedByUserId = invitedByUserId;
        NormalizedEmail = normalizedEmail;
        TokenHash = tokenHash;
        ExpiresUtc = createdUtc.ToUniversalTime().AddDays(2);
    }

    public Guid Id { get; private set; }
    public Guid FamilyId { get; private set; }
    public Guid InvitedByUserId { get; private set; }
    public string NormalizedEmail { get; private set; } = string.Empty;
    public string TokenHash { get; private set; } = string.Empty;
    public DateTimeOffset ExpiresUtc { get; private set; }
    public DateTimeOffset? AcceptedUtc { get; private set; }

    public bool CanAccept(string normalizedEmail, DateTimeOffset now) =>
        AcceptedUtc is null && ExpiresUtc > now &&
        string.Equals(NormalizedEmail, normalizedEmail, StringComparison.Ordinal);

    public bool TryAccept(string normalizedEmail, DateTimeOffset now)
    {
        if (!CanAccept(normalizedEmail, now))
            return false;
        AcceptedUtc = now.ToUniversalTime();
        return true;
    }
}
