using System.ComponentModel.DataAnnotations;
using FamilyHub.Web.Services.Auth;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace FamilyHub.Web.Pages.Account;

public sealed class RegisterModel(AuthApiClient api, IWebHostEnvironment environment,
    ILogger<RegisterModel> logger) : PageModel
{
    [BindProperty]
    public RegisterInput Input { get; set; } = new();

    public bool Registered { get; private set; }

    public IActionResult OnGet() => environment.IsDevelopment() ? Page() : NotFound();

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
            Registered = await api.RegisterAsync(Input.Email.Trim(), Input.Password);
            if (!Registered)
                ModelState.AddModelError(string.Empty, "Registrierung nicht möglich. Prüfe deine Angaben.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException)
        {
            logger.LogWarning("Registration API request failed: {ErrorType}", ex.GetType().Name);
            ModelState.AddModelError(string.Empty, "Registrierung momentan nicht möglich. Bitte versuche es erneut.");
        }

        return Page();
    }

    public sealed class RegisterInput
    {
        [Required, EmailAddress, StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required, StringLength(256, MinimumLength = 15), DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required, StringLength(256), Compare(nameof(Password)), DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
