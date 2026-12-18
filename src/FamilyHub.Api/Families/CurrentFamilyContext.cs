using FamilyHub.Application.Families;

namespace FamilyHub.Api.Families;

public sealed class CurrentFamilyContext : ICurrentFamily
{
    private FamilyAccess? _access;

    public FamilyAccess Require() => _access ??
        throw new InvalidOperationException("No verified family context for this request.");

    internal void Establish(FamilyAccess access)
    {
        if (access.UserId == Guid.Empty || access.FamilyId == Guid.Empty)
            throw new InvalidOperationException("Invalid family context.");

        if (_access is not null && _access != access)
            throw new InvalidOperationException("Family context cannot change within a request.");

        _access = access;
    }
}
