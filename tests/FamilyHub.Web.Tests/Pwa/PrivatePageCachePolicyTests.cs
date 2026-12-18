using FamilyHub.Web.Services.Pwa;
using Microsoft.AspNetCore.Http;

namespace FamilyHub.Web.Tests.Pwa;

public sealed class PrivatePageCachePolicyTests
{
    [Theory]
    [InlineData("/account/login", null, true)]
    [InlineData("/account/logout", null, true)]
    [InlineData("/families/invitations", null, true)]
    [InlineData("/mealplans", null, true)]
    [InlineData("/meals", null, true)]
    [InlineData("/shopping", null, true)]
    [InlineData("/_blazor/negotiate", "application/json", true)]
    [InlineData("/other", "text/html; charset=utf-8", true)]
    [InlineData("/manifest.webmanifest", "application/manifest+json", false)]
    [InlineData("/icons/icon-512.png", "image/png", false)]
    [InlineData("/familyhub.css", "text/css", false)]
    [InlineData("/meals-public", "application/json", false)]
    public void CorrectlyClassifiesResponses(string path, string? contentType, bool expected)
    {
        Assert.Equal(expected, PrivatePageCachePolicy.ShouldPreventCaching(new PathString(path), contentType));
    }
}
