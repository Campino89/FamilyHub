namespace FamilyHub.Application.Families;

/// <summary>A family membership verified for one authenticated API request.</summary>
public sealed record FamilyAccess(Guid UserId, FamilySummary Family)
{
    public Guid FamilyId => Family.Id;
}

public interface ICurrentFamily
{
    // Fails closed if a protected request has not established its family context.
    FamilyAccess Require();
}
