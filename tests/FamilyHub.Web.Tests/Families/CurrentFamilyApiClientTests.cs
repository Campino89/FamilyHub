using System.Net;
using System.Net.Http.Json;
using FamilyHub.Web.Services.Families;

namespace FamilyHub.Web.Tests.Families;

public sealed class CurrentFamilyApiClientTests
{
    [Fact]
    public async Task Validate_SendsFamilyHeaderAndBearer()
    {
        var id = Guid.NewGuid();
        var api = new FamilyApiClient(new Factory(request =>
        {
            Assert.Equal("/api/families/current", request.RequestUri!.AbsolutePath);
            Assert.Equal(id.ToString("D"), Assert.Single(request.Headers.GetValues("X-Family-Id")));
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("test-token", request.Headers.Authorization.Parameter);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new FamilyInfo(id, "Test", "Owner"))
            };
        }));
        Assert.Equal(id, (await api.ValidateSelectionAsync(id, "test-token", CancellationToken.None))!.Id);
    }

    [Fact]
    public async Task Validate_ForbiddenReturnsNull()
    {
        var api = new FamilyApiClient(new Factory(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));
        Assert.Null(await api.ValidateSelectionAsync(Guid.NewGuid(), "test-token", CancellationToken.None));
    }

    private sealed class Factory(Func<HttpRequestMessage, HttpResponseMessage> respond) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) =>
            new(new Handler(respond)) { BaseAddress = new Uri("https://localhost:7089") };
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken) => Task.FromResult(respond(request));
    }
}
