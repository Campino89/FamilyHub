using System.Net.Http.Headers;
using System.Security.Claims;
using FamilyHub.Web.Services.Auth;
using Microsoft.AspNetCore.Components.Authorization;

namespace FamilyHub.Web.Services.Families;

public interface IFamilyDataClientFactory
{
    Task<HttpClient> CreateAsync();
}

public sealed class FamilyDataContextException(string message) : Exception(message);

/// <summary>Scoped to the server-rendered page or interactive Blazor circuit.</summary>
public sealed class FamilyDataClientFactory(IHttpClientFactory clients,
    AuthenticationStateProvider authenticationState, LocalAuthSessionStore sessions,
    ActiveFamilySelectionStore selection) : IFamilyDataClientFactory
{
    private Guid? _pinnedFamily;
    private string? _pinnedSession;

    public async Task<HttpClient> CreateAsync()
    {
        var principal = (await authenticationState.GetAuthenticationStateAsync()).User;
        var id = principal.FindFirstValue(LocalAuthSessionStore.SessionClaim);
        var session = sessions.Get(id);

        if (principal.Identity?.IsAuthenticated != true || session is null ||
            !string.Equals(principal.Identity.Name, session.Email, StringComparison.Ordinal))
            throw new FamilyDataContextException("Bitte melde dich erneut an.");

        var familyId = selection.Get(session.Id);
        if (!familyId.HasValue || familyId.Value == Guid.Empty)
            throw new FamilyDataContextException("Bitte zuerst unter Meine Familien eine Familie auswählen.");

        // Do not let an old browser tab silently perform writes in the newly
        // selected family using UI state loaded from another family.
        if (_pinnedFamily.HasValue &&
            (_pinnedFamily != familyId || _pinnedSession != session.Id))
            throw new FamilyDataContextException("Die aktive Familie wurde geändert. Bitte lade die Seite vollständig neu.");

        _pinnedFamily = familyId;
        _pinnedSession = session.Id;

        // This named client disables cookies and redirects. A fresh HttpClient
        // gets headers for only this server-side operation; no pooled handler
        // holds per-user state.
        var client = clients.CreateClient("FamilyHubAuthApi");
        if (client.BaseAddress?.Scheme != Uri.UriSchemeHttps)
        {
            client.Dispose();
            throw new FamilyDataContextException("Für den Zugriff auf Familiendaten ist HTTPS erforderlich.");
        }

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.AccessToken);
        client.DefaultRequestHeaders.Add("X-Family-Id", familyId.Value.ToString("D"));
        return client;
    }
}
