using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace FamilyHub.Web.Services.Families;

public sealed record InvitationInfo(string Code, DateTimeOffset ExpiresUtc)
{
    public override string ToString() => nameof(InvitationInfo);
}

public sealed class InvitationApiClient(IHttpClientFactory factory)
{
    public async Task<InvitationInfo?> CreateAsync(Guid familyId, string email,
        string token, CancellationToken ct)
    {
        using var response = await PostAsync($"/api/families/{familyId}/invitations",
            new { email }, token, ct);
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<InvitationInfo>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Missing invitation response.");
    }

    public async Task<bool> AcceptAsync(string code, string token, CancellationToken ct)
    {
        using var response = await PostAsync("/api/families/invitations/accept", new { code }, token, ct);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    private async Task<HttpResponseMessage> PostAsync(string path, object payload,
        string token, CancellationToken ct)
    {
        using var client = factory.CreateClient("FamilyHubAuthApi");
        if (client.BaseAddress?.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("Invitation API requires HTTPS.");

        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request, ct);
    }
}
