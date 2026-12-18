using Microsoft.AspNetCore.Identity;

namespace FamilyHub.Infrastructure.Identity;

public sealed class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() => Id = Guid.NewGuid();
}
