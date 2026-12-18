using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Components.Authorization;

namespace FamilyHub.Web.Services.Auth;

public static class WebAuthenticationExtensions
{
    public static IServiceCollection AddFamilyHubWebAuthentication(
        this IServiceCollection services, IConfiguration configuration)
    {
        services.AddMemoryCache();
        services.AddSingleton<LocalAuthSessionStore>();
        services.AddScoped<AuthApiClient>();

        services.AddHttpClient("FamilyHubAuthApi", client =>
        {
            client.BaseAddress = new Uri(configuration["ApiBaseUrl"]
                ?? throw new InvalidOperationException("ApiBaseUrl is missing."));
        }).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false
        });

        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
            .AddCookie(options =>
            {
                options.Cookie.Name = "__Host-FamilyHub";
                options.Cookie.Path = "/";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.LoginPath = "/account/login";
                options.LogoutPath = "/account/logout";
                options.ExpireTimeSpan = TimeSpan.FromHours(1);
                options.SlidingExpiration = false;
                options.Events.OnValidatePrincipal = async context =>
                {
                    var sessionId = context.Principal?.FindFirstValue(LocalAuthSessionStore.SessionClaim);
                    var store = context.HttpContext.RequestServices.GetRequiredService<LocalAuthSessionStore>();
                    var session = store.Get(sessionId);
                    if (session is null ||
                        !string.Equals(context.Principal?.Identity?.Name, session.Email, StringComparison.Ordinal))
                    {
                        context.RejectPrincipal();
                        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                    }
                };
            });

        services.AddAuthorization();
        services.AddCascadingAuthenticationState();
        services.AddAntiforgery(options => options.Cookie.SecurePolicy = CookieSecurePolicy.Always);
        services.AddRazorPages();
        return services;
    }
}
