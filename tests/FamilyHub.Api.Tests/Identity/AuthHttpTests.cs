using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyHub.Infrastructure.Data;
using FamilyHub.Infrastructure.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyHub.Api.Tests.Identity;

public sealed class AuthHttpTests : IDisposable
{
    private const string Email = "person@example.test";
    private const string Password = "a local test passphrase";
    private readonly AuthApiFactory _factory = new();
    private readonly HttpClient _client;

    public AuthHttpTests()
    {
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false,
            HandleCookies = false
        });
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        if (!db.Database.IsSqlite())
            throw new InvalidOperationException("Auth tests must use SQLite.");
        db.Database.EnsureCreated();
    }

    [Fact]
    public async Task Register_CreatesUnconfirmedUserAndSendsConfirmationLink()
    {
        using var response = await Register();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("/api/auth/confirmEmail", _factory.Emails.ConfirmationLink(Email));
        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        var user = await db.Users.SingleAsync();
        Assert.Equal(Email, user.Email);
        Assert.False(user.EmailConfirmed);
        Assert.False(string.IsNullOrEmpty(user.PasswordHash));
        Assert.NotEqual(Password, user.PasswordHash);
    }

    [Fact]
    public async Task Login_BeforeConfirmation_Returns401()
    {
        using var registration = await Register();
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        using var login = await Login();
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }

    [Fact]
    public async Task ConfirmAndLogin_IssuesTokensAndCanReadAccountDetails()
    {
        await RegisterAndConfirm();
        using var login = await Login();
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var token = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var access = token.RootElement.GetProperty("accessToken").GetString();
        Assert.False(string.IsNullOrWhiteSpace(access));
        Assert.False(string.IsNullOrWhiteSpace(token.RootElement.GetProperty("refreshToken").GetString()));

        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", access);
        using var info = await _client.GetAsync("/api/auth/manage/info");
        Assert.Equal(HttpStatusCode.OK, info.StatusCode);
        using var account = JsonDocument.Parse(await info.Content.ReadAsStringAsync());
        Assert.Equal(Email, account.RootElement.GetProperty("email").GetString());
        Assert.True(account.RootElement.GetProperty("isEmailConfirmed").GetBoolean());
    }

    [Fact]
    public async Task AccountDetails_WithoutToken_Returns401()
    {
        using var response = await _client.GetAsync("/api/auth/manage/info");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AccountDetails_WithInvalidToken_Returns401()
    {
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "invalid-token");
        using var response = await _client.GetAsync("/api/auth/manage/info");
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Register_InvalidPassword_Returns400()
    {
        using var response = await Register("short");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Register_DuplicateEmail_Returns400()
    {
        using var first = await Register();
        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        using var another = await Register();
        Assert.Equal(HttpStatusCode.BadRequest, another.StatusCode);
    }

    [Fact]
    public async Task Login_WrongPassword_ThenLockoutRejectsCorrectPassword()
    {
        await RegisterAndConfirm();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            using var invalid = await Login("wrong password");
            Assert.Equal(HttpStatusCode.Unauthorized, invalid.StatusCode);
        }
        using var valid = await Login();
        Assert.Equal(HttpStatusCode.Unauthorized, valid.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FamilyHubDbContext>();
        var user = await db.Users.SingleAsync();
        Assert.True(user.LockoutEnd.HasValue && user.LockoutEnd.Value > DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Refresh_ValidToken_ReturnsNewAccessToken()
    {
        await RegisterAndConfirm();
        using var login = await Login();
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var tokens = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        var refreshToken = tokens.RootElement.GetProperty("refreshToken").GetString();
        using var response = await _client.PostAsJsonAsync("/api/auth/refresh", new { refreshToken });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var refreshed = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.False(string.IsNullOrWhiteSpace(refreshed.RootElement.GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task AuthEndpoint_RejectsPlainHttp()
    {
        using var insecure = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("http://localhost"),
            AllowAutoRedirect = false
        });
        using var response = await insecure.PostAsJsonAsync("/api/auth/register",
            new { email = Email, password = Password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task AuthEndpoint_IsNotMappedInProduction()
    {
        using var productionFactory = new AuthApiFactory("Production");
        using var production = productionFactory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        using var response = await production.PostAsJsonAsync("/api/auth/register",
            new { email = Email, password = Password });
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private Task<HttpResponseMessage> Register(string password = Password) =>
        _client.PostAsJsonAsync("/api/auth/register", new { email = Email, password });

    private Task<HttpResponseMessage> Login(string password = Password) =>
        _client.PostAsJsonAsync("/api/auth/login?useCookies=false", new { email = Email, password });

    private async Task RegisterAndConfirm()
    {
        using var registration = await Register();
        Assert.Equal(HttpStatusCode.OK, registration.StatusCode);
        using var confirmation = await _client.GetAsync(_factory.Emails.ConfirmationLink(Email));
        Assert.Equal(HttpStatusCode.OK, confirmation.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
