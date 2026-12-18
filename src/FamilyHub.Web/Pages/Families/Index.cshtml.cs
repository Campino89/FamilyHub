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
public sealed class IndexModel(FamilyApiClient api, LocalAuthSessionStore sessions,
    IWebHostEnvironment environment, ILogger<IndexModel> logger, ActiveFamilySelectionStore selection) : PageModel
{
    [BindProperty]
    [Required(ErrorMessage = "Bitte gib einen Familiennamen ein.")]
    [StringLength(100, ErrorMessage = "Der Name darf höchstens 100 Zeichen lang sein.")]
    public string Name { get; set; } = string.Empty;

    public IReadOnlyList<FamilyInfo> Families { get; private set; } = [];
    public bool ListLoaded { get; private set; }
    public Guid? ActiveFamilyId { get; private set; }

    public Task<IActionResult> OnGetAsync() => ExecuteAsync(false);
    public Task<IActionResult> OnPostAsync() => ExecuteAsync(true);

    public Task<IActionResult> OnPostSelectAsync(Guid? familyId) => ExecuteAsync(false, familyId, true);

    private async Task<IActionResult> ExecuteAsync(bool create, Guid? selectionId = null, bool select = false)
    {
        if (!environment.IsDevelopment())
            return NotFound();
        if (!Request.IsHttps)
            return BadRequest("HTTPS ist erforderlich.");

        var id = User.FindFirstValue(LocalAuthSessionStore.SessionClaim);
        var session = sessions.Get(id);
        if (session is null)
            return await ExpireSessionAsync(id);

        try
        {
            var ct = HttpContext.RequestAborted;
            if (select)
            {
                // Name belongs to the separate create form, not the selection form.
                ModelState.Clear();
                if (selectionId.HasValue && selectionId.Value != Guid.Empty &&
                    await api.ValidateSelectionAsync(selectionId.Value, session.AccessToken, ct) is not null &&
                    selection.Select(id, selectionId.Value))
                    return Redirect("/families");

                ModelState.AddModelError(string.Empty, "Diese Familie kann nicht ausgewählt werden.");
            }

            if (create && ModelState.IsValid)
            {
                if (await api.CreateAsync(Name.Trim(), session.AccessToken, ct))
                    return Redirect("/families");

                ModelState.AddModelError(string.Empty, "Der Familienname ist ungültig.");
            }

            Families = await api.ListAsync(session.AccessToken, ct);
            ActiveFamilyId = selection.Get(id);
            if (ActiveFamilyId.HasValue && !Families.Any(f => f.Id == ActiveFamilyId.Value))
            {
                selection.Clear(id);
                ActiveFamilyId = null;
            }
            ListLoaded = true;
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return await ExpireSessionAsync(id);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            logger.LogWarning("Family API request failed: {ErrorType}", ex.GetType().Name);
            ModelState.AddModelError(string.Empty, "Familien konnten momentan nicht geladen oder gespeichert werden. Bitte lade die Seite neu.");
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
