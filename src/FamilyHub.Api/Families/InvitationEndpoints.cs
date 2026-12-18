using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FamilyHub.Application.Families;
using FamilyHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace FamilyHub.Api.Families;

public static class InvitationEndpoints
{
    public static void MapInvitationEndpoints(this RouteGroupBuilder group)
    {
        group.MapPost("/{familyId:guid}/invitations", CreateAsync);
        group.MapPost("/invitations/accept", AcceptAsync);
    }

    private static async Task<IResult> CreateAsync(Guid familyId, CreateInvitationRequest request,
        ClaimsPrincipal principal, UserManager<ApplicationUser> users,
        FamilyInvitationService invitations, HttpContext context, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var user = await users.GetUserAsync(principal);
        if (user is not { EmailConfirmed: true } || user.Id == Guid.Empty)
            return Results.Unauthorized();

        var email = request.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email) || email.Length > 256 ||
            !new EmailAddressAttribute().IsValid(email))
            return Results.BadRequest();

        var normalized = users.NormalizeEmail(email);
        if (string.IsNullOrWhiteSpace(normalized) || normalized.Length > 256)
            return Results.BadRequest();

        var result = await invitations.CreateAsync(user.Id, familyId, normalized, ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> AcceptAsync(AcceptInvitationRequest request,
        ClaimsPrincipal principal, UserManager<ApplicationUser> users,
        FamilyInvitationService invitations, HttpContext context, CancellationToken ct)
    {
        context.Response.Headers.CacheControl = "no-store";
        var user = await users.GetUserAsync(principal);
        if (user is not { EmailConfirmed: true } || user.Id == Guid.Empty ||
            string.IsNullOrWhiteSpace(user.NormalizedEmail))
            return Results.Unauthorized();

        var accepted = await invitations.AcceptAsync(user.Id, user.NormalizedEmail, request.Code, ct);
        return accepted ? Results.NoContent() : Results.BadRequest();
    }

    public sealed record CreateInvitationRequest(string? Email);
    public sealed record AcceptInvitationRequest(string? Code)
    {
        public override string ToString() => nameof(AcceptInvitationRequest);
    }
}
