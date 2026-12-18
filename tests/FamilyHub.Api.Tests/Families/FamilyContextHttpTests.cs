using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyHub.Api.Tests.Identity;
using FamilyHub.Application.Families;
using FamilyHub.Domain.Families;
using FamilyHub.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyHub.Api.Tests.Families;

public sealed class FamilyContextHttpTests : IDisposable
{
    private const string Password = "a local test passphrase";
    private readonly AuthApiFactory _factory = new();
    private readonly HttpClient _client;

    public FamilyContextHttpTests()
    {
        _client = CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("Family tests must use SQLite.");
        db.Database.EnsureCreated();
    }


    [Fact]
    public async Task Current_AnonymousReturns401()
    {
        using var response = await ReadCurrentAsync(_client, Guid.NewGuid().ToString("D"));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Current_MissingHeaderReturns403()
    {
        await SignInAsync(_client, "owner@example.test");
        using var response = await ReadCurrentAsync(_client);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Current_InvalidOrMultipleHeadersReturn403()
    {
        await SignInAsync(_client, "owner@example.test");
        var family = await CreateFamilyAsync(_client, "Test");
        var valid = family.Id.ToString("D");
        foreach (var headers in new[]
        {
            new[] { "invalid" },
            new[] { Guid.Empty.ToString("D") },
            new[] { valid, valid },
            new[] { valid + "," + valid }
        })
        {
            using var response = await ReadCurrentAsync(_client, headers);
            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }
    }

    [Fact]
    public async Task Current_SwitchesBetweenOwnFamiliesPerRequest()
    {
        await SignInAsync(_client, "owner@example.test");
        var first = await CreateFamilyAsync(_client, "First");
        var second = await CreateFamilyAsync(_client, "Second");
        foreach (var id in new[] { first.Id, second.Id, first.Id })
        {
            using var response = await ReadCurrentAsync(_client, id.ToString("D"));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            var family = Assert.IsType<FamilySummary>(await response.Content.ReadFromJsonAsync<FamilySummary>());
            Assert.Equal(id, family.Id);
            Assert.Equal("Owner", family.Role);
        }
        using var noHeader = await ReadCurrentAsync(_client);
        Assert.Equal(HttpStatusCode.Forbidden, noHeader.StatusCode);
    }

    [Fact]
    public async Task Current_ForeignAndUnknownFamiliesBothReturn403()
    {
        using var stranger = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(stranger, "stranger@example.test");
        var family = await CreateFamilyAsync(_client, "Private");
        using var foreign = await ReadCurrentAsync(stranger, family.Id.ToString("D"));
        using var missing = await ReadCurrentAsync(stranger, Guid.NewGuid().ToString("D"));
        Assert.Equal(HttpStatusCode.Forbidden, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, missing.StatusCode);
    }

    [Fact]
    public async Task Current_InvitedMemberIsAllowed()
    {
        using var member = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(member, "member@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        using var invitationResponse = await _client.PostAsJsonAsync($"/api/families/{family.Id}/invitations",
            new { email = "member@example.test" });
        Assert.Equal(HttpStatusCode.OK, invitationResponse.StatusCode);
        var invitation = Assert.IsType<InvitationCreated>(await invitationResponse.Content.ReadFromJsonAsync<InvitationCreated>());
        using var accepted = await member.PostAsJsonAsync("/api/families/invitations/accept", new { code = invitation.Code });
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

        using var response = await ReadCurrentAsync(member, family.Id.ToString("D"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var context = Assert.IsType<FamilySummary>(await response.Content.ReadFromJsonAsync<FamilySummary>());
        Assert.Equal(family.Id, context.Id);
        Assert.Equal("Member", context.Role);
    }

    private static async Task<HttpResponseMessage> ReadCurrentAsync(HttpClient client, params string[] familyHeaders)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/families/current");
        if (familyHeaders.Length > 0)
            request.Headers.TryAddWithoutValidation("X-Family-Id", familyHeaders);
        return await client.SendAsync(request);
    }

    private HttpClient CreateClient(string address = "https://localhost") =>
        _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri(address),
            AllowAutoRedirect = false,
            HandleCookies = false
        });

    private async Task SignInAsync(HttpClient client, string email)
    {
        using var registration = await client.PostAsJsonAsync("/api/auth/register", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        using var confirmation = await client.GetAsync(_factory.Emails.ConfirmationLink(email));
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
        using var login = await client.PostAsJsonAsync("/api/auth/login?useCookies=false", new { email, password = Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var access = tokens.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(access));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
    }

    private static async Task<FamilySummary> CreateFamilyAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync("/api/families", new { name });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return Assert.IsType<FamilySummary>(await response.Content.ReadFromJsonAsync<FamilySummary>());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
