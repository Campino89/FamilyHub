using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyHub.Web.Services.Families;

namespace FamilyHub.Web.Tests.Families;

public sealed class FamilyApiClientTests
{
    [Fact]
    public async Task List_UsesBearerTokenAndReturnsFamilies()
    {
        var id = Guid.NewGuid();
        var api = new FamilyApiClient(new Factory(request =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/families", request.RequestUri!.AbsolutePath);
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("session-token", request.Headers.Authorization.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new[] { new FamilyInfo(id, "Test", "Owner") })
            });
        }));
        var family = Assert.Single(await api.ListAsync("session-token", CancellationToken.None));
        Assert.Equal(id, family.Id);
        Assert.Equal("Owner", family.Role);
    }

    [Fact]
    public async Task Create_SendsOnlyNameAndBearerToken()
    {
        var api = new FamilyApiClient(new Factory(async request =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/families", request.RequestUri!.AbsolutePath);
            Assert.Equal("session-token", request.Headers.Authorization!.Parameter);
            using var json = JsonDocument.Parse(await request.Content!.ReadAsStringAsync());
            Assert.Equal("Test", json.RootElement.GetProperty("name").GetString());
            Assert.Single(json.RootElement.EnumerateObject());
            return new HttpResponseMessage(HttpStatusCode.Created);
        }));
        Assert.True(await api.CreateAsync("Test", "session-token", CancellationToken.None));
    }

    [Fact]
    public async Task PlainHttp_RejectsBeforeSendingToken()
    {
        var calls = 0;
        var api = new FamilyApiClient(new Factory(_ =>
        {
            calls++;
            throw new Exception("Unexpected HTTP call");
        }, "http://localhost:5005"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            api.ListAsync("session-token", CancellationToken.None));
        Assert.Equal(0, calls);
    }

    private sealed class Factory(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond,
        string url = "https://localhost:7089") : IHttpClientFactory
    {
        public HttpClient CreateClient(string name)
        {
            Assert.Equal("FamilyHubAuthApi", name);
            return new HttpClient(new Handler(respond)) { BaseAddress = new Uri(url) };
        }
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => respond(request);
    }
}
