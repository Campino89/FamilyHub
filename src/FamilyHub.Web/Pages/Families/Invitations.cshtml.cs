using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Security.Claims;
using FamilyHub.Web.Services.Auth;
using FamilyHub.Web.Services.Families;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FamilyHub.Web.Pages.Families;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvitationsModel(InvitationApiClient api, LocalAuthSessionStore sessions,
    IWebHostEnvironment environment, ILogger<InvitationsModel> logger) : PageModel
{
    [BindProperty]
    [Required, StringLength(256)]
    public string Value { get; set; } = string.Empty;

    public Guid? FamilyId { get; private set; }
    public InvitationInfo? Created { get; private set; }

    public IActionResult OnGet(Guid? familyId)
    {
        if (!environment.IsDevelopment())
            return NotFound();
        FamilyId = familyId;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid? familyId)
    {
        if (!environment.IsDevelopment())
            return NotFound();
        if (!Request.IsHttps)
            return BadRequest();

        FamilyId = familyId;
        var id = User.FindFirstValue(LocalAuthSessionStore.SessionClaim);
        var session = sessions.Get(id);
        if (session is null)
            return await ExpireSessionAsync(id);

        if (!ModelState.IsValid)
            return Page();

        try
        {
            var ct = HttpContext.RequestAborted;
            if (familyId.HasValue)
            {
                Created = await api.CreateAsync(familyId.Value, Value.Trim(), session.AccessToken, ct);
                if (Created is null)
                    ModelState.AddModelError(string.Empty, "Einladung konnte nicht erstellt werden.");
            }
            else
            {
                if (await api.AcceptAsync(Value.Trim(), session.AccessToken, ct))
                    return Redirect("/families");

                ModelState.AddModelError(string.Empty,
                    "Einladung ungültig, abgelaufen, bereits verwendet oder für ein anderes Konto bestimmt.");
            }
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return await ExpireSessionAsync(id);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            logger.LogWarning("Invitation request failed: {ErrorType}", ex.GetType().Name);
            ModelState.AddModelError(string.Empty, "Die Anfrage konnte momentan nicht abgeschlossen werden.");
        }

        // Do not echo submitted invitation secrets into HTML form values.
        if (!familyId.HasValue)
        {
            ModelState.Remove(nameof(Value));
            Value = string.Empty;
        }

        return Page();
    }

    private async Task<IActionResult> ExpireSessionAsync(string? id)
    {
        sessions.Remove(id);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return Redirect("/account/login");
    }
}
