using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FamilyHub.Web.Services.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FamilyHub.Web.Pages.Account;

public sealed class LoginModel(
    AuthApiClient api, LocalAuthSessionStore sessions, IWebHostEnvironment environment,
    ILogger<LoginModel> logger) : PageModel
{
    [BindProperty]
    public LoginInput Input { get; set; } = new();

    public IActionResult OnGet() => !environment.IsDevelopment()
        ? NotFound()
        : User.Identity?.IsAuthenticated == true ? Redirect("/mealplans") : Page();

    public async Task<IActionResult> OnPostAsync()
    {
        if (!environment.IsDevelopment())
            return NotFound();
        if (!Request.IsHttps)
            return BadRequest("HTTPS ist erforderlich.");
        if (!ModelState.IsValid)
            return Page();

        try
        {
            var result = await api.LoginAsync(Input.Email.Trim(), Input.Password);
            if (result is null)
            {
                ModelState.AddModelError(string.Empty, "Anmeldung nicht möglich. Prüfe E-Mail, Passwort und E-Mail-Bestätigung.");
                return Page();
            }

            sessions.Remove(User.FindFirstValue(LocalAuthSessionStore.SessionClaim));
            var session = sessions.Create(result);
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, session.Email),
                new Claim(LocalAuthSessionStore.SessionClaim, session.Id)
            }, CookieAuthenticationDefaults.AuthenticationScheme);

            try
            {
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                    new ClaimsPrincipal(identity), new AuthenticationProperties
                    {
                        IsPersistent = false,
                        AllowRefresh = false,
                        ExpiresUtc = session.ExpiresUtc
                    });
            }
            catch
            {
                sessions.Remove(session.Id);
                throw;
            }

            return Redirect("/mealplans");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or System.Text.Json.JsonException)
        {
            // Do not log request content, tokens or passwords.
            logger.LogWarning("Authentication API request failed: {ErrorType}", ex.GetType().Name);
            ModelState.AddModelError(string.Empty, "Anmeldung momentan nicht möglich. Bitte versuche es erneut.");
            return Page();
        }
    }

    public sealed class LoginInput
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(256), DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
    }
}
