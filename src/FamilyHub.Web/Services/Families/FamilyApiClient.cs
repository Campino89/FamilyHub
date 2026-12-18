using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace FamilyHub.Web.Services.Families;

public sealed record FamilyInfo(Guid Id, string Name, string Role);

public sealed class FamilyApiClient(IHttpClientFactory factory)
{
    public async Task<IReadOnlyList<FamilyInfo>> ListAsync(string accessToken, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/families");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FamilyInfo[]>(cancellationToken: ct)
            ?? throw new InvalidOperationException("Missing families response.");
    }

    public async Task<bool> CreateAsync(string name, string accessToken, CancellationToken ct)
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/families")
        {
            Content = JsonContent.Create(new { name })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        using var response = await client.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.BadRequest)
            return false;
        response.EnsureSuccessStatusCode();
        return true;
    }

    private HttpClient CreateClient()
    {
        var client = factory.CreateClient("FamilyHubAuthApi");
        if (client.BaseAddress?.Scheme != Uri.UriSchemeHttps)
        {
            client.Dispose();
            throw new InvalidOperationException("Family API requires HTTPS.");
        }
        return client;
    }
}
