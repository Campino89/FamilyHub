using System.Net;
using FamilyHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;

namespace FamilyHub.Api.Identity;

/// <summary>
/// Local development only. No emails are sent, and tokens are never logged in production.
/// Replace with a real email delivery service before exposing account endpoints.
/// </summary>
public sealed class DevelopmentIdentityEmailSender(
    IHostEnvironment environment, ILogger<DevelopmentIdentityEmailSender> logger)
    : IEmailSender<ApplicationUser>
{
    public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink) =>
        WriteLocalMessage("E-Mail bestätigen", WebUtility.HtmlDecode(confirmationLink));

    public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink) =>
        WriteLocalMessage("Passwort zurücksetzen", WebUtility.HtmlDecode(resetLink));

    public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode) =>
        WriteLocalMessage("Passwort-Reset-Code", resetCode);

    private Task WriteLocalMessage(string purpose, string value)
    {
        if (!environment.IsDevelopment())
            throw new InvalidOperationException("Development email sender is disabled outside Development.");

        // Do not share or forward these console messages. Links and codes are credentials.
        logger.LogInformation("LOCAL DEVELOPMENT ONLY - {Purpose}: {Value}", purpose, value);
        return Task.CompletedTask;
    }
}
