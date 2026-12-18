using System.Net;
using System.Net.Http.Json;
using FamilyHub.Web.Services.Auth;
using Microsoft.Extensions.Caching.Memory;

namespace FamilyHub.Web.Tests.Auth;

public sealed class WebAuthenticationTests
{
    [Fact]
    public async Task Login_UsesBearerTokenForAccountLookup()
    {
        var calls = 0;
        var api = new AuthApiClient(new Factory(request =>
        {
            calls++;
            if (calls == 1)
            {
                Assert.Equal("/api/auth/login?useCookies=false", request.RequestUri!.PathAndQuery);
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { accessToken = "test-token", expiresIn = 3600 })
                };
            }
            Assert.Equal("/api/auth/manage/info", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization.Parameter);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { email = "confirmed@example.test", isEmailConfirmed = true })
            };
        }));
        var result = Assert.IsType<AuthLoginResult>(await api.LoginAsync("input@example.test", "test"));
        Assert.Equal("confirmed@example.test", result.Email);
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Login_Unauthorized_ReturnsNull()
    {
        var api = new AuthApiClient(new Factory(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized)));
        Assert.Null(await api.LoginAsync("test@example.test", "wrong"));
    }

    [Fact]
    public async Task Login_PlainHttp_RejectsBeforeSendingCredentials()
    {
        var calls = 0;
        var api = new AuthApiClient(new Factory(_ =>
        {
            calls++;
            throw new Exception("Unexpected HTTP call");
        }, "http://localhost:5005"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => api.LoginAsync("test@example.test", "password"));
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task Register_BadRequest_ReturnsFalse()
    {
        var api = new AuthApiClient(new Factory(_ => new HttpResponseMessage(HttpStatusCode.BadRequest)));
        Assert.False(await api.RegisterAsync("test@example.test", "short"));
    }

    [Fact]
    public void SessionStore_CreatesUniqueSessionsAndRemovesOnLogout()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var store = new LocalAuthSessionStore(cache);
        var login = new AuthLoginResult("test@example.test", "test-token", 3600);
        var first = store.Create(login);
        var second = store.Create(login);
        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal("test-token", store.Get(first.Id)!.AccessToken);
        store.Remove(first.Id);
        Assert.Null(store.Get(first.Id));
        Assert.NotNull(store.Get(second.Id));
    }

    [Fact]
    public void SessionStore_DoesNotOutliveApiToken()
    {
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var store = new LocalAuthSessionStore(cache);
        var session = store.Create(new AuthLoginResult("test@example.test", "test-token", 120));
        Assert.True(session.ExpiresUtc <= DateTimeOffset.UtcNow.AddSeconds(120));
        Assert.Throws<ArgumentException>(() =>
            store.Create(new AuthLoginResult("test@example.test", "test-token", 0)));
    }

    private sealed class Factory(Func<HttpRequestMessage, HttpResponseMessage> respond,
        string url = "https://localhost:7089") : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("FamilyHubAuthApi", name);
            return new HttpClient(new Handler(respond)) { BaseAddress = new Uri(url) };
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(respond(request));
    }
}
