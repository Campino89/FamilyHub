using Microsoft.AspNetCore.Http;

namespace FamilyHub.Web.Services.Pwa;

public static class PrivatePageCachePolicy
{
    public static bool ShouldPreventCaching(PathString path, string? contentType) =>
        contentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true
        || path.StartsWithSegments("/account")
        || path.StartsWithSegments("/families")
        || path.StartsWithSegments("/mealplans")
        || path.StartsWithSegments("/meals")
        || path.StartsWithSegments("/shopping")
        || path.StartsWithSegments("/_blazor");
}
