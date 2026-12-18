using System.Security.Claims;
using FamilyHub.Application.Families;
using FamilyHub.Domain.Families;
using FamilyHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;

namespace FamilyHub.Api.Families;

public static class FamilyEndpoints
{
    public static void MapFamilyEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/families")
            .RequireAuthorization(new AuthorizeAttribute
            {
                AuthenticationSchemes = IdentityConstants.BearerScheme
            });

        group.MapGet("", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapPost("", CreateAsync);
        group.MapInvitationEndpoints();
        group.MapGet("/current", (ICurrentFamily current, HttpContext http) =>
        {
            http.Response.Headers.CacheControl = "no-store";
            return Results.Ok(current.Require().Family);
        }).RequireAuthorization(FamilyAccessAuthorization.Policy);
    }

    private static async Task<IResult> ListAsync(ClaimsPrincipal principal,
        UserManager<ApplicationUser> users, FamilyService families, CancellationToken ct)
    {
        var actor = await FindActorAsync(principal, users);
        if (actor is null)
            return Results.Unauthorized();

        return Results.Ok(await families.ListAsync(actor.Id, ct));
    }

    private static async Task<IResult> GetAsync(Guid id, ClaimsPrincipal principal,
        UserManager<ApplicationUser> users, FamilyService families, CancellationToken ct)
    {
        var actor = await FindActorAsync(principal, users);
        if (actor is null)
            return Results.Unauthorized();

        var family = await families.GetAsync(actor.Id, id, ct);
        return family is null ? Results.NotFound() : Results.Ok(family);
    }

    private static async Task<IResult> CreateAsync(CreateFamilyRequest request, ClaimsPrincipal principal,
        UserManager<ApplicationUser> users, FamilyService families, CancellationToken ct)
    {
        var actor = await FindActorAsync(principal, users);
        if (actor is null)
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(request.Name) || request.Name.Trim().Length > Family.MaxNameLength)
            return Results.ValidationProblem(new Dictionary<string, string[]>
            {
                ["name"] = ["Family name must contain 1 to 100 characters."]
            });

        // Never accept owner or acting user IDs from client input.
        var family = await families.CreateAsync(actor.Id, request.Name!, ct);
        return Results.Created($"/api/families/{family.Id}", family);
    }

    private static async Task<ApplicationUser?> FindActorAsync(ClaimsPrincipal principal,
        UserManager<ApplicationUser> users)
    {
        var user = await users.GetUserAsync(principal);
        return user is { EmailConfirmed: true } && user.Id != Guid.Empty ? user : null;
    }

    public sealed record CreateFamilyRequest(string? Name);
}
