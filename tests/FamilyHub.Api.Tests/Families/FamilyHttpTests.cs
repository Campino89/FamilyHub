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

public sealed class FamilyHttpTests : IDisposable
{
    private const string Password = "a local test passphrase";
    private readonly AuthApiFactory _factory = new();
    private readonly HttpClient _client;

    public FamilyHttpTests()
    {
        _client = CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("Family tests must use SQLite.");
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task AnonymousRequests_Return401()
    {
        using var create = await _client.PostAsJsonAsync("/api/families", new { name = "Test" });
        using var list = await _client.GetAsync("/api/families");
        using var detail = await _client.GetAsync($"/api/families/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, detail.StatusCode);
    }

    [Fact]
    public async Task InvalidBearer_Returns401()
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        using var response = await _client.GetAsync("/api/families");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Create_UsesAuthenticatedUserAsOwner_AndPersistsFamily()
    {
        await SignInAsync(_client, "owner@example.test");
        var spoofedUserId = Guid.NewGuid();
        using var response = await _client.PostAsJsonAsync("/api/families",
            new { name = "  Meine Familie  ", ownerUserId = spoofedUserId, userId = spoofedUserId, role = "Member" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var summary = Assert.IsType<FamilySummary>(await response.Content.ReadFromJsonAsync<FamilySummary>());
        Assert.Equal("Meine Familie", summary.Name);
        Assert.Equal("Owner", summary.Role);
        Assert.NotEqual(Guid.Empty, summary.Id);
        using var detail = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        var user = await db.Users.SingleAsync();
        var member = await db.FamilyMembers.SingleAsync();
        Assert.Equal(user.Id, member.UserId);
        Assert.Equal(summary.Id, member.FamilyId);
        Assert.Equal(FamilyMemberRole.Owner, member.Role);
    }

    [Fact]
    public async Task ListAndDetail_OnlyExposeOwnFamilies()
    {
        using var otherClient = CreateClient();
        await SignInAsync(_client, "first@example.test");
        await SignInAsync(otherClient, "second@example.test");
        var first = await CreateFamilyAsync(_client, "First");
        var second = await CreateFamilyAsync(otherClient, "Second");

        var firstList = await _client.GetFromJsonAsync<FamilySummary[]>("/api/families");
        var secondList = await otherClient.GetFromJsonAsync<FamilySummary[]>("/api/families");
        Assert.Equal(first.Id, Assert.Single(firstList!).Id);
        Assert.Equal(second.Id, Assert.Single(secondList!).Id);

        using var foreign = await _client.GetAsync($"/api/families/{second.Id}");
        using var missing = await _client.GetAsync($"/api/families/{Guid.NewGuid()}");
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
    }

    [Fact]
    public async Task InvalidNames_Return400AndCreateNothing()
    {
        await SignInAsync(_client, "names@example.test");
        foreach (var name in new string?[] { null, "", "   ", new string('x', 101) })
        {
            using var response = await _client.PostAsJsonAsync("/api/families", new { name });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
        var families = await _client.GetFromJsonAsync<FamilySummary[]>("/api/families");
        Assert.Empty(families!);
    }

    [Fact]
    public async Task MultipleFamilies_AreAllowedForOneUser()
    {
        await SignInAsync(_client, "multiple@example.test");
        var first = await CreateFamilyAsync(_client, "Same name");
        var second = await CreateFamilyAsync(_client, "Same name");
        Assert.NotEqual(first.Id, second.Id);
        var families = await _client.GetFromJsonAsync<FamilySummary[]>("/api/families");
        Assert.Equal(2, families!.Length);
    }

    [Fact]
    public async Task PlainHttp_IsRejected()
    {
        using var insecure = CreateClient("http://localhost");
        using var response = await insecure.GetAsync("/api/families");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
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
