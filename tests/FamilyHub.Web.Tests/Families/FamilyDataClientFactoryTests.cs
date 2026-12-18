using System.Security.Claims;
using FamilyHub.Web.Services.Auth;
using FamilyHub.Web.Services.Families;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.Extensions.Caching.Memory;

namespace FamilyHub.Web.Tests.Families;

public sealed class FamilyDataClientFactoryTests
{
    [Fact]
    public async Task SelectedFamily_SendsServerSideTokenAndFamilyHeader()
    {
        using var fixture = new Fixture();
        var familyId = Guid.NewGuid();
        fixture.Selections.Select(fixture.Session.Id, familyId);

        using var client = await fixture.Factory.CreateAsync();
        Assert.Equal("Bearer", client.DefaultRequestHeaders.Authorization!.Scheme);
        Assert.Equal("test-token", client.DefaultRequestHeaders.Authorization.Parameter);
        Assert.Equal(familyId.ToString("D"), Assert.Single(client.DefaultRequestHeaders.GetValues("X-Family-Id")));
    }

    [Fact]
    public async Task MissingSelection_RejectsBeforeCreatingHttpClient()
    {
        using var fixture = new Fixture();
        await Assert.ThrowsAsync<FamilyDataContextException>(() => fixture.Factory.CreateAsync());
        Assert.Equal(0, fixture.Clients.Calls);
    }

    [Fact]
    public async Task RevokedSession_RejectsEvenWithPreviouslyAuthenticatedPrincipal()
    {
        using var fixture = new Fixture();
        fixture.Selections.Select(fixture.Session.Id, Guid.NewGuid());
        fixture.Sessions.Remove(fixture.Session.Id);
        await Assert.ThrowsAsync<FamilyDataContextException>(() => fixture.Factory.CreateAsync());
        Assert.Equal(0, fixture.Clients.Calls);
    }

    [Fact]
    public async Task ChangingFamilyInAnotherTab_CannotReuseOldCircuit()
    {
        using var fixture = new Fixture();
        fixture.Selections.Select(fixture.Session.Id, Guid.NewGuid());
        using var original = await fixture.Factory.CreateAsync();
        fixture.Selections.Select(fixture.Session.Id, Guid.NewGuid());
        await Assert.ThrowsAsync<FamilyDataContextException>(() => fixture.Factory.CreateAsync());
        Assert.Equal(1, fixture.Clients.Calls);
    }

    [Fact]
    public async Task PlainHttp_RejectsBeforeReturningTokenBearingClient()
    {
        using var fixture = new Fixture("http://localhost:5005");
        fixture.Selections.Select(fixture.Session.Id, Guid.NewGuid());
        await Assert.ThrowsAsync<FamilyDataContextException>(() => fixture.Factory.CreateAsync());
    }

    private sealed class Fixture : IDisposable
    {
        private readonly MemoryCache _cache = new(new MemoryCacheOptions());
        public LocalAuthSessionStore Sessions { get; }
        public ActiveFamilySelectionStore Selections { get; }
        public LocalAuthSession Session { get; }
        public FakeClientFactory Clients { get; }
        public FamilyDataClientFactory Factory { get; }

        public Fixture(string baseUrl = "https://localhost:7089")
        {
            Sessions = new LocalAuthSessionStore(_cache);
            Selections = new ActiveFamilySelectionStore(_cache, Sessions);
            Session = Sessions.Create(new AuthLoginResult("person@example.test", "test-token", 3600));
            Clients = new FakeClientFactory(baseUrl);
            var identity = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.Name, Session.Email),
                new Claim(LocalAuthSessionStore.SessionClaim, Session.Id)
            }, "test");
            Factory = new FamilyDataClientFactory(Clients,
                new FakeAuthenticationStateProvider(new ClaimsPrincipal(identity)), Sessions, Selections);
        }

        public void Dispose() => _cache.Dispose();
    }

    private sealed class FakeAuthenticationStateProvider(ClaimsPrincipal principal) : AuthenticationStateProvider
    {
        public override Task<AuthenticationState> GetAuthenticationStateAsync() =>
            Task.FromResult(new AuthenticationState(principal));
    }

    public sealed class FakeClientFactory(string baseUrl) : IHttpClientFactory
    {
        public int Calls { get; private set; }

        public HttpClient CreateClient(string name)
        {
            Assert.Equal("FamilyHubAuthApi", name);
            Calls++;
            return new HttpClient { BaseAddress = new Uri(baseUrl) };
        }
    }
}
