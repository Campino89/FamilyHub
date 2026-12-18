using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace FamilyHub.Web.Services.Auth;

public sealed class AuthApiClient(IHttpClientFactory factory)
{
    public async Task<bool> RegisterAsync(string email, string password)
    {
        using var client = CreateClient();
        using var response = await client.PostAsJsonAsync("/api/auth/register", new { email, password });
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return false;

        response.EnsureSuccessStatusCode();
        return true;
    }

    public async Task<AuthLoginResult?> LoginAsync(string email, string password)
    {
        using var client = CreateClient();
        using var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=false", new { email, password });
        if (login.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.BadRequest or HttpStatusCode.Forbidden)
            return null;

        login.EnsureSuccessStatusCode();
        var token = await login.Content.ReadFromJsonAsync<TokenResponse>();
        if (token is null || string.IsNullOrWhiteSpace(token.AccessToken) || token.ExpiresIn <= 0)
            throw new InvalidOperationException("Invalid Identity token response.");

        // Obtain the canonical account email from the authenticated API, not the input.
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/auth/manage/info");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var info = await client.SendAsync(request);
        info.EnsureSuccessStatusCode();
        var account = await info.Content.ReadFromJsonAsync<AccountInfo>();
        if (account is null || string.IsNullOrWhiteSpace(account.Email) || !account.IsEmailConfirmed)
            throw new InvalidOperationException("Invalid or unconfirmed Identity account.");

        // Do not keep refresh tokens until a server-side renewal flow is implemented.
        return new AuthLoginResult(account.Email, token.AccessToken, token.ExpiresIn);
    }

    private HttpClient CreateClient()
    {
        var client = factory.CreateClient("FamilyHubAuthApi");
        if (client.BaseAddress?.Scheme != Uri.UriSchemeHttps)
        {
            client.Dispose();
            throw new InvalidOperationException("Authentication requires an HTTPS API URL.");
        }

        return client;
    }

    private sealed record TokenResponse(string AccessToken, int ExpiresIn)
    {
        public override string ToString() => nameof(TokenResponse);
    }
    private sealed record AccountInfo(string Email, bool IsEmailConfirmed);
}

// This DTO is server-only. Never serialize it to a browser or log it.
public sealed record AuthLoginResult(string Email, string AccessToken, int ExpiresIn)
{
    public override string ToString() => nameof(AuthLoginResult);
}
