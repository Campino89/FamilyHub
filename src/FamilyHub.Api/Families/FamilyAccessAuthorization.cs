using FamilyHub.Application.Families;
using FamilyHub.Infrastructure.Identity;
using FamilyHub.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace FamilyHub.Api.Families;

public static class FamilyAccessAuthorization
{
    public const string Policy = "FamilyMembership";
    public const string HeaderName = "X-Family-Id";

    public static IServiceCollection AddFamilyAccessAuthorization(this IServiceCollection services)
    {
        services.AddScoped<CurrentFamilyContext>();
        services.AddScoped<FamilyDataScope>();
        services.AddScoped<ICurrentFamily>(sp => sp.GetRequiredService<CurrentFamilyContext>());
        services.AddScoped<IAuthorizationHandler, FamilyMembershipHandler>();

        services.AddAuthorization(options => options.AddPolicy(Policy, policy =>
        {
            policy.AddAuthenticationSchemes(IdentityConstants.BearerScheme);
            policy.RequireAuthenticatedUser();
            policy.AddRequirements(new FamilyMembershipRequirement());
        }));

        return services;
    }
}

public sealed class FamilyMembershipRequirement : IAuthorizationRequirement { }

public sealed class FamilyMembershipHandler(UserManager<ApplicationUser> users,
    FamilyService families, CurrentFamilyContext current, FamilyDataScope dataScope)
    : AuthorizationHandler<FamilyMembershipRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        FamilyMembershipRequirement requirement)
    {
        if (context.Resource is not HttpContext http || !http.Request.IsHttps ||
            context.User.Identity?.IsAuthenticated != true)
            return;

        if (!http.Request.Headers.TryGetValue(FamilyAccessAuthorization.HeaderName, out var values) ||
            values.Count != 1 || !Guid.TryParseExact(values[0], "D", out var familyId) ||
            familyId == Guid.Empty)
            return;

        var actor = await users.GetUserAsync(context.User);
        if (actor is not { EmailConfirmed: true } || actor.Id == Guid.Empty)
            return;

        var family = await families.GetAsync(actor.Id, familyId, http.RequestAborted);
        if (family is null)
            return;

        current.Establish(new FamilyAccess(actor.Id, family));
        dataScope.Establish(family.Id);
        context.Succeed(requirement);
    }
}
