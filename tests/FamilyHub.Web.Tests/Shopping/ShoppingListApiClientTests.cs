using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyHub.Web.Services;
using FamilyHub.Web.Services.Families;

namespace FamilyHub.Web.Tests.Shopping;

public sealed class ShoppingListApiClientTests
{
    private static readonly Guid ItemId = Guid.NewGuid();
    private static readonly ShoppingListDto List = new(Guid.NewGuid(), 2026, 40,
        new[] { new ShoppingListItemDto(ItemId, "Milch", false, "Manual") });

    [Fact]
    public async Task Get_MissingList_ReturnsNull()
    {
        var client = Create((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            Assert.Equal("/api/shoppinglists/2026/40", request.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        Assert.Null(await client.GetAsync(2026, 40));
    }

    [Fact]
    public async Task Get_ValidJson_ReturnsList()
    {
        var client = Create((_, _) => Ok());
        var result = Assert.IsType<ShoppingListDto>(await client.GetAsync(2026, 40));
        Assert.Equal(List.Id, result.Id);
        Assert.Equal("Milch", Assert.Single(result.Items).Name);
    }

    [Fact]
    public async Task Generate_MissingPlan_ProvidesHelpfulMessage()
    {
        var client = Create((request, _) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/shoppinglists/2026/40/generate", request.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });
        var error = await Assert.ThrowsAsync<ShoppingListApiException>(() => client.GenerateAsync(2026, 40));
        Assert.Contains("Wochenplan", error.Message);
    }

    [Fact]
    public async Task AddItem_SendsExpectedJson()
    {
        var client = Create((request, body) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal("/api/shoppinglists/2026/40/items", request.RequestUri!.AbsolutePath);
            using var json = JsonDocument.Parse(body);
            Assert.Equal("Milch", json.RootElement.GetProperty("name").GetString());
            return Ok();
        });
        Assert.Equal(List.Id, (await client.AddItemAsync(2026, 40, "Milch")).Id);
    }

    [Fact]
    public async Task SetCompleted_SendsExpectedJson()
    {
        var client = Create((request, body) =>
        {
            Assert.Equal(HttpMethod.Put, request.Method);
            Assert.Equal($"/api/shoppinglists/2026/40/items/{ItemId}", request.RequestUri!.AbsolutePath);
            using var json = JsonDocument.Parse(body);
            Assert.True(json.RootElement.GetProperty("isCompleted").GetBoolean());
            return Ok();
        });
        await client.SetCompletedAsync(2026, 40, ItemId, true);
    }

    [Fact]
    public async Task Delete_AcceptsNoContent()
    {
        var client = Create((request, _) =>
        {
            Assert.Equal(HttpMethod.Delete, request.Method);
            Assert.Equal($"/api/shoppinglists/2026/40/items/{ItemId}", request.RequestUri!.AbsolutePath);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        });
        await client.DeleteItemAsync(2026, 40, ItemId);
    }

    [Fact]
    public async Task BadRequest_ReturnsApiMessage()
    {
        var client = Create((_, _) => new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = JsonContent.Create(new { message = "Ungültiger Name." })
        });
        var error = await Assert.ThrowsAsync<ShoppingListApiException>(() => client.AddItemAsync(2026, 40, ""));
        Assert.Equal("Ungültiger Name.", error.Message);
    }

    private static HttpResponseMessage Ok() =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(List) };

    private static ShoppingListApiClient Create(Func<HttpRequestMessage, string, HttpResponseMessage> respond) =>
        new(new FakeFactory(respond));

    private sealed class FakeFactory(Func<HttpRequestMessage, string, HttpResponseMessage> respond)
        : IFamilyDataClientFactory
    {
        public Task<HttpClient> CreateAsync()
        {
             // Client is created via IFamilyDataClientFactory.
            return Task.FromResult(new HttpClient(new FakeHandler(respond))
            {
                BaseAddress = new Uri("https://localhost:7089")
            });
        }
    }

    private sealed class FakeHandler(Func<HttpRequestMessage, string, HttpResponseMessage> respond)
        : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond(request, body);
        }
    }
}
