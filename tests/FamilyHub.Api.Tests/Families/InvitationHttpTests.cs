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

public sealed class InvitationHttpTests : IDisposable
{
    private const string Password = "a local test passphrase";
    private readonly AuthApiFactory _factory = new();
    private readonly HttpClient _client;

    public InvitationHttpTests()
    {
        _client = CreateClient();
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("Family tests must use SQLite.");
        db.Database.EnsureCreated();
    }


    [Fact]
    public async Task OwnerCanInvite_ConfirmedRecipientCanJoinOnlyOnce()
    {
        using var recipient = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(recipient, "recipient@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        var invitation = await InviteAsync(_client, family.Id, "recipient@example.test");

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        var stored = await db.FamilyInvitations.AsNoTracking().SingleAsync();
        Assert.NotEqual(invitation.Code, stored.TokenHash);
        Assert.Equal(64, stored.TokenHash.Length);
        Assert.Null(stored.AcceptedUtc);

        using var accepted = await AcceptAsync(recipient, invitation.Code);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        var list = await recipient.GetFromJsonAsync<FamilySummary[]>("/api/families");
        var member = Assert.Single(list!);
        Assert.Equal(family.Id, member.Id);
        Assert.Equal("Member", member.Role);

        using var repeated = await AcceptAsync(recipient, invitation.Code);
        Assert.Equal(HttpStatusCode.BadRequest, repeated.StatusCode);
        Assert.Equal(2, await db.FamilyMembers.CountAsync());
        Assert.NotNull((await db.FamilyInvitations.AsNoTracking().SingleAsync()).AcceptedUtc);
    }

    [Fact]
    public async Task WrongAccountCannotConsumeInvitation()
    {
        using var recipient = CreateClient();
        using var stranger = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(recipient, "recipient@example.test");
        await SignInAsync(stranger, "stranger@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        var invitation = await InviteAsync(_client, family.Id, "RECIPIENT@example.test");

        using var wrong = await AcceptAsync(stranger, invitation.Code);
        Assert.Equal(HttpStatusCode.BadRequest, wrong.StatusCode);
        Assert.Empty((await stranger.GetFromJsonAsync<FamilySummary[]>("/api/families"))!);
        using var valid = await AcceptAsync(recipient, invitation.Code.ToLowerInvariant());
        Assert.Equal(HttpStatusCode.NoContent, valid.StatusCode);
    }

    [Fact]
    public async Task NonmemberCannotCreateInvitation()
    {
        using var stranger = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(stranger, "stranger@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        using var response = await stranger.PostAsJsonAsync($"/api/families/{family.Id}/invitations",
            new { email = "another@example.test" });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OrdinaryMemberCannotInviteOthers()
    {
        using var member = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(member, "member@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        var invitation = await InviteAsync(_client, family.Id, "member@example.test");
        using var accepted = await AcceptAsync(member, invitation.Code);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);

        using var forbidden = await member.PostAsJsonAsync($"/api/families/{family.Id}/invitations",
            new { email = "another@example.test" });
        Assert.Equal(HttpStatusCode.NotFound, forbidden.StatusCode);
    }

    [Fact]
    public async Task ExpiredInvitationIsRejected()
    {
        using var recipient = CreateClient();
        await SignInAsync(_client, "owner@example.test");
        await SignInAsync(recipient, "recipient@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        var invitation = await InviteAsync(_client, family.Id, "recipient@example.test");

        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
            var stored = await db.FamilyInvitations.SingleAsync();
            db.Entry(stored).Property(x => x.ExpiresUtc).CurrentValue = DateTimeOffset.UtcNow.AddMinutes(-1);
            await db.SaveChangesAsync();
        }

        using var response = await AcceptAsync(recipient, invitation.Code);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty((await recipient.GetFromJsonAsync<FamilySummary[]>("/api/families"))!);
    }

    [Fact]
    public async Task AnonymousRequestsAreRejected()
    {
        using var create = await _client.PostAsJsonAsync($"/api/families/{Guid.NewGuid()}/invitations",
            new { email = "recipient@example.test" });
        using var accept = await AcceptAsync(_client, new string('A', 64));
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, accept.StatusCode);
    }

    [Fact]
    public async Task InvalidEmailAndCodesAreRejected()
    {
        await SignInAsync(_client, "owner@example.test");
        var family = await CreateFamilyAsync(_client, "Shared");
        using var invalidEmail = await _client.PostAsJsonAsync($"/api/families/{family.Id}/invitations",
            new { email = "not-an-email" });
        Assert.Equal(HttpStatusCode.BadRequest, invalidEmail.StatusCode);
        foreach (var code in new[] { "short", new string('Z', 64), new string('A', 64) })
        {
            using var invalidCode = await AcceptAsync(_client, code);
            Assert.Equal(HttpStatusCode.BadRequest, invalidCode.StatusCode);
        }
    }

    private static async Task<InvitationCreated> InviteAsync(HttpClient client, Guid familyId, string email)
    {
        using var response = await client.PostAsJsonAsync($"/api/families/{familyId}/invitations",
            new { email });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true);
        return Assert.IsType<InvitationCreated>(await response.Content.ReadFromJsonAsync<InvitationCreated>());
    }

    private static Task<HttpResponseMessage> AcceptAsync(HttpClient client, string code) =>
        client.PostAsJsonAsync("/api/families/invitations/accept", new { code });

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
