using FamilyHub.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyHub.Infrastructure.Identity;

public static class IdentityServiceCollectionExtensions
{
    // Shared by standalone infrastructure tests and the API's Identity endpoint registration.
    public static void ConfigureOptions(IdentityOptions options)
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 15;
        options.Password.RequireDigit = false;
        options.Password.RequireLowercase = false;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.SignIn.RequireConfirmedEmail = true;
    }

    public static IServiceCollection AddFamilyHubIdentity(this IServiceCollection services)
    {
        services.AddIdentityCore<ApplicationUser>(ConfigureOptions)
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<FamilyHubDbContext>();
        return services;
    }
}
